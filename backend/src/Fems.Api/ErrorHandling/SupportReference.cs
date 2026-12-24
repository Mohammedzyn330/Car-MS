using System.Diagnostics;

namespace Fems.Api.ErrorHandling;

/// <summary>Gives the framework's own error answers (404, 400) the reference in the same form as the log.</summary>
public static class SupportReference
{
    public static void AddTo(ProblemDetailsContext context) =>
        context.ProblemDetails.Extensions["traceId"] =
            Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier;
}
