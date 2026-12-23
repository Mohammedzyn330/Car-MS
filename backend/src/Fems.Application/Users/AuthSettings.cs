using System.ComponentModel.DataAnnotations;

namespace Fems.Application.Users;

/// <summary>Login rules from the "Auth" section of appsettings.json (decisions Q34 and Q35).</summary>
public sealed class AuthSettings
{
    public const string Section = "Auth";

    [Range(8, 128)]
    public required int PasswordMinLength { get; init; }

    [Range(1, 100)]
    public required int MaxFailedAttempts { get; init; }

    [Range(1, 1440)]
    public required int LockoutMinutes { get; init; }

    [Range(1, 1440)]
    public required int IdleMinutes { get; init; }

    /// <summary>Per network address, so an office that shares one address needs some room.</summary>
    [Range(1, int.MaxValue)]
    public required int LoginRequestsPerMinute { get; init; }

    /// <summary>PBKDF2-HMAC-SHA512 rounds. Raising it re-hashes each password at the next login.</summary>
    [Range(210_000, int.MaxValue)]
    public required int PasswordHashIterations { get; init; }
}
