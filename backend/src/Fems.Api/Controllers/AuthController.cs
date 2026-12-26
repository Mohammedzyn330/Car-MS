using System.Security.Claims;
using Fems.Api.Authentication;
using Fems.Api.DTOs;
using Fems.Api.ErrorHandling;
using Fems.Application.Access;
using Fems.Application.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    ILoginService loginService, IAccessService access, IOptions<AuthSettings> settings) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.LoginRateLimit)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        switch (await loginService.LoginAsync(request.Email, request.Password, cancellationToken))
        {
            case LoginResult.Success user:
                return Ok(await StartSessionAsync(user, cancellationToken));

            case LoginResult.Locked locked:
                return RefuseLocked(locked);

            case LoginResult.Deactivated:
                return Refuse(StatusCodes.Status403Forbidden, ErrorCodes.AccountDeactivated,
                    "The account is not active.");

            default:
                return Refuse(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials,
                    "The email or password is wrong.");
        }
    }

    /// <summary>The user's own password. Works with a temporary password, when nothing else does.</summary>
    [HttpPost("password")]
    [Authorize]
    [EnableRateLimiting(AuthenticationExtensions.LoginRateLimit)]
    public async Task<ActionResult<SessionResponse>> ChangePassword(
        ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await loginService.ChangePasswordAsync(
            User.GetUserId()!.Value, request.CurrentPassword, request.NewPassword, cancellationToken);
        return result switch
        {
            LoginResult.Success user => Ok(await StartSessionAsync(user, cancellationToken)),
            LoginResult.Locked locked => RefuseLocked(locked),
            _ => Refuse(StatusCodes.Status409Conflict, ErrorCodes.WrongPassword,
                "The current password is wrong.", ("field", "currentPassword")),
        };
    }

    /// <summary>Who is signed in. Also tells the frontend whether the session is still valid.</summary>
    [HttpGet("session")]
    [Authorize]
    public async Task<ActionResult<SessionResponse>> Session(CancellationToken cancellationToken) =>
        Ok(await ToSessionAsync(cancellationToken));

    /// <summary>The user's own language. Also with a temporary password, so the next page is already in this language.</summary>
    [HttpPut("language")]
    [Authorize]
    public async Task<IActionResult> SetLanguage(LanguageRequest request, CancellationToken cancellationToken)
    {
        await loginService.SetLanguageAsync(User.GetUserId()!.Value, request.Language, cancellationToken);
        return NoContent();
    }

    /// <summary>Works without a session too, so signing out twice is not an error.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is { } userId) await loginService.RecordLogoutAsync(userId, cancellationToken);
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    private async Task<SessionResponse> StartSessionAsync(LoginResult.Success user, CancellationToken cancellationToken)
    {
        HttpContext.User = SessionPrincipal.Create(user);
        await HttpContext.SignInAsync(HttpContext.User);
        return await ToSessionAsync(cancellationToken);
    }

    private ObjectResult RefuseLocked(LoginResult.Locked locked) => Refuse(
        StatusCodes.Status403Forbidden, ErrorCodes.AccountLocked, "The account is locked after too many wrong tries.",
        ("minutes", (int)Math.Ceiling(locked.Remaining.TotalMinutes)));

    private async Task<SessionResponse> ToSessionAsync(CancellationToken cancellationToken)
    {
        var profile = await loginService.GetProfileAsync(User.GetUserId()!.Value, cancellationToken);
        return new SessionResponse(
            User.FindFirstValue(ClaimTypes.Email)!, profile.Name, settings.Value.IdleMinutes, User.MustChangePassword(),
            profile.Language, profile.Roles, await access.ListPermissionsAsync(cancellationToken));
    }

    private ObjectResult Refuse(int status, string code, string title, params (string Key, object Value)[] details)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title);
        problem.Extensions["code"] = code;
        foreach (var (key, value) in details) problem.Extensions[key] = value;
        return StatusCode(status, problem);
    }
}
