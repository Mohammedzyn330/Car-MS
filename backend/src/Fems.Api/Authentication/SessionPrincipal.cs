using System.Security.Claims;
using Fems.Application.Users;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Fems.Api.Authentication;

/// <summary>What the encrypted session cookie holds. No permissions: those are checked in the database.</summary>
public static class SessionPrincipal
{
    private const string StampClaim = "stamp";
    private const string TemporaryPasswordClaim = "temporary-password";

    public static ClaimsPrincipal Create(LoginResult.Success user) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(StampClaim, user.SecurityStamp),
            .. user.MustChangePassword ? [new Claim(TemporaryPasswordClaim, "")] : Array.Empty<Claim>(),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));

    public static long? GetUserId(this ClaimsPrincipal principal) =>
        long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Only for the screen. A changed password starts a new session, so this cannot be out of date.</summary>
    public static bool MustChangePassword(this ClaimsPrincipal principal) =>
        principal.HasClaim(claim => claim.Type == TemporaryPasswordClaim);

    public static string? GetSecurityStamp(this ClaimsPrincipal principal) => principal.FindFirstValue(StampClaim);
}
