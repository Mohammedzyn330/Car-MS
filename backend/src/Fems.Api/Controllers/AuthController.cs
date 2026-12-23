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
                HttpContext.User = SessionPrincipal.Create(user);
                await HttpContext.SignInAsync(HttpContext.User);
                return Ok(await ToSessionAsync(cancellationToken));

            case LoginResult.Locked locked:
                return Refuse(StatusCodes.Status403Forbidden, ErrorCodes.AccountLocked,
                    "The account is locked after too many wrong tries.",
                    ("minutes", (int)Math.Ceiling(locked.Remaining.TotalMinutes)));

            case LoginResult.Deactivated:
                return Refuse(StatusCodes.Status403Forbidden, ErrorCodes.AccountDeactivated,
                    "The account is not active.");

            default:
                return Refuse(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials,
                    "The email or password is wrong.");
        }
    }

    /// <summary>Who is signed in. Also tells the frontend whether the session is still valid.</summary>
    [HttpGet("session")]
    [Authorize]
    public async Task<ActionResult<SessionResponse>> Session(CancellationToken cancellationToken) =>
        Ok(await ToSessionAsync(cancellationToken));

    /// <summary>Works without a session too, so signing out twice is not an error.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    private async Task<SessionResponse> ToSessionAsync(CancellationToken cancellationToken) => new(
        User.FindFirstValue(ClaimTypes.Email)!, settings.Value.IdleMinutes,
        await access.ListPermissionsAsync(cancellationToken));

    private ObjectResult Refuse(int status, string code, string title, params (string Key, object Value)[] details)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, status, title);
        problem.Extensions["code"] = code;
        foreach (var (key, value) in details) problem.Extensions[key] = value;
        return StatusCode(status, problem);
    }
}
