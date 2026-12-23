using Fems.Application.Common;
using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.ErrorHandling;

/// <summary>
/// Logs the full exception and returns a safe answer. The trace id links the two,
/// so support can find the log entry from the reference the user sees.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        var (status, code) = Classify(exception);
        var isClientError = status < StatusCodes.Status500InternalServerError;

        logger.Log(
            isClientError ? LogLevel.Warning : LogLevel.Error,
            exception,
            "Request {Method} {Path} failed with status {Status}. Reference {Reference}",
            httpContext.Request.Method, httpContext.Request.Path, status, traceId);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = isClientError
                ? "The request is not valid. Check it and try again."
                : "Something went wrong. Please try again.",
            Extensions =
            {
                ["code"] = code,
                ["traceId"] = traceId,
            },
        };

        if (exception is RuleException { Field: { } field }) problem.Extensions["field"] = field;

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            problem, options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }

    private static (int Status, string Code) Classify(Exception exception) => exception switch
    {
        RuleException rule => (StatusCodes.Status409Conflict, rule.Code),
        NotFoundException => (StatusCodes.Status404NotFound, ErrorCodes.NotFound),
        AccessDeniedException => (StatusCodes.Status403Forbidden, ErrorCodes.Forbidden),
        BadHttpRequestException bad => (bad.StatusCode, ErrorCodes.BadRequest),
        _ => (StatusCodes.Status500InternalServerError, ErrorCodes.Unexpected),
    };
}
