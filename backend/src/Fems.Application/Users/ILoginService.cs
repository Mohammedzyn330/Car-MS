namespace Fems.Application.Users;

public interface ILoginService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken);

    /// <summary>The signed-in user's email, or null when the session must end (deactivated or password changed).</summary>
    Task<string?> FindSessionEmailAsync(long userId, string securityStamp, CancellationToken cancellationToken);
}

public abstract record LoginResult
{
    public sealed record Success(long UserId, string Email, string SecurityStamp) : LoginResult;

    /// <summary>Unknown email or wrong password. The caller must not tell which of the two.</summary>
    public sealed record InvalidCredentials : LoginResult;

    public sealed record Locked(TimeSpan Remaining) : LoginResult;

    /// <summary>Only returned when the password was right.</summary>
    public sealed record Deactivated : LoginResult;
}
