namespace Fems.Application.Users;

public interface ILoginService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the user's own password. A wrong current password counts as a wrong login try.
    /// Success carries the new stamp: every other session of the user ends.
    /// </summary>
    Task<LoginResult> ChangePasswordAsync(
        long userId, string currentPassword, string newPassword, CancellationToken cancellationToken);

    /// <summary>The signed-in user's email, or null when the session must end (deactivated or password changed).</summary>
    Task<string?> FindSessionEmailAsync(long userId, string securityStamp, CancellationToken cancellationToken);

    Task<UserProfile> GetProfileAsync(long userId, CancellationToken cancellationToken);

    Task SetLanguageAsync(long userId, string language, CancellationToken cancellationToken);

    /// <summary>For the audit log.</summary>
    Task RecordLogoutAsync(long userId, CancellationToken cancellationToken);
}

/// <param name="Name">The name of the employee. Null for an account that is not a person.</param>
/// <param name="Language">"en" or "ar", or null when the user has not chosen yet.</param>
/// <param name="Roles">The names of the roles that count today.</param>
public sealed record UserProfile(string? Name, string? Language, IReadOnlyList<string> Roles);

public abstract record LoginResult
{
    public sealed record Success(long UserId, string Email, string SecurityStamp, bool MustChangePassword) : LoginResult;

    /// <summary>Unknown email or wrong password. The caller must not tell which of the two.</summary>
    public sealed record InvalidCredentials : LoginResult;

    public sealed record Locked(TimeSpan Remaining) : LoginResult;

    /// <summary>Only returned when the password was right.</summary>
    public sealed record Deactivated : LoginResult;
}
