using System.Threading.RateLimiting;
using Fems.Api.ErrorHandling;
using Fems.Application.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Fems.Api.Authentication;

public static class AuthenticationExtensions
{
    public const string LoginRateLimit = "login";
    public const string UploadRateLimit = "upload";

    /// <summary>Marks a request the page made by itself, so it does not count as user activity.</summary>
    public const string PassiveHeader = "X-Fems-Passive";

    public static IServiceCollection AddFemsAuthentication(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<AuthSettings>()
            .Bind(configuration.GetSection(AuthSettings.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            // Browsers accept the safer "__Host-" name only over https, which local development does not use.
            options.Cookie.Name = environment.IsDevelopment() ? "fems" : "__Host-fems";
            ConfigureCookie(options);
        });
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<IOptions<AuthSettings>>((cookie, auth) =>
                cookie.ExpireTimeSpan = TimeSpan.FromMinutes(auth.Value.IdleMinutes));

        // Safe by default: an endpoint that does not say who may use it is refused for everyone.
        // Endpoints say it with [RequirePermission], [Authorize] (any signed-in user) or [AllowAnonymous].
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddAuthorizationBuilder().SetFallbackPolicy(
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireAssertion(_ => false).Build());

        return services.AddRateLimiter(ConfigureRateLimit);
    }

    private static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict; // Other sites cannot make requests as the user.
        options.SlidingExpiration = true;

        // This is an API: answer with a status code, not with a redirect to a login page.
        options.Events.OnRedirectToLogin = context => SetStatus(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => SetStatus(context, StatusCodes.Status403Forbidden);

        // By default the time is only extended in the second half, which could sign out an active user early.
        options.Events.OnCheckSlidingExpiration = context =>
        {
            context.ShouldRenew = !context.Request.Headers.ContainsKey(PassiveHeader);
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = EndSessionIfUserChangedAsync;
    }

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }

    /// <summary>A deactivated user is out at the next request, not when the session runs out.</summary>
    private static async Task EndSessionIfUserChangedAsync(CookieValidatePrincipalContext context)
    {
        var loginService = context.HttpContext.RequestServices.GetRequiredService<ILoginService>();
        var principal = context.Principal!;

        if (principal.GetUserId() is not { } userId
            || principal.GetSecurityStamp() is not { } stamp
            || await loginService.FindSessionEmailAsync(userId, stamp, context.HttpContext.RequestAborted) is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
    }

    private static void ConfigureRateLimit(Microsoft.AspNetCore.RateLimiting.RateLimiterOptions options)
    {
        options.AddPolicy(LoginRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IOptions<AuthSettings>>().Value.LoginRequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
            }));

        options.AddPolicy(UploadRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("Files:UploadsPerMinute", 60),
                Window = TimeSpan.FromMinutes(1),
            }));

        options.OnRejected = async (context, cancellationToken) =>
        {
            var response = context.HttpContext.Response;
            response.StatusCode = StatusCodes.Status429TooManyRequests;
            await response.WriteAsJsonAsync(
                new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many tries. Wait one minute and try again.",
                    Extensions = { ["code"] = ErrorCodes.TooManyRequests },
                },
                options: null, contentType: "application/problem+json", cancellationToken);
        };
    }
}
