using Fems.Application.Users;
using Fems.Domain.Users;
using Fems.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Fems.Infrastructure.Users;

public sealed class LoginService(
    FemsDbContext db,
    UserManager<User> users,
    IPasswordHasher<User> hasher,
    ILogger<LoginService> logger) : ILoginService
{
    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        // The row stays locked until the end, so logins for one account run one after another.
        // Without this, many guesses sent at the same moment could pass the limit of wrong tries.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var normalizedEmail = users.NormalizeEmail(email.Trim());
        var user = await db.Users
            .FromSql($"SELECT * FROM Users WITH (UPDLOCK) WHERE NormalizedEmail = {normalizedEmail}")
            .SingleOrDefaultAsync(cancellationToken);

        var result = user is null ? UnknownEmail(email, password) : await CheckAsync(user, password);

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<string?> FindSessionEmailAsync(
        long userId, string securityStamp, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.Id == userId && u.IsActive && u.SecurityStamp == securityStamp)
            .Select(u => u.Email)
            .SingleOrDefaultAsync(cancellationToken);

    private LoginResult UnknownEmail(string email, string password)
    {
        // Take as long as a real check, so the response time does not show which emails exist.
        hasher.HashPassword(new User { Email = email }, password);
        return new LoginResult.InvalidCredentials();
    }

    private async Task<LoginResult> CheckAsync(User user, string password)
    {
        if (await users.IsLockedOutAsync(user)) return Locked(user);

        if (!await users.CheckPasswordAsync(user, password))
        {
            EnsureSaved(await users.AccessFailedAsync(user));
            if (!await users.IsLockedOutAsync(user)) return new LoginResult.InvalidCredentials();

            logger.LogWarning("User {UserId} is locked after too many wrong passwords", user.Id);
            return Locked(user);
        }

        if (!user.IsActive) return new LoginResult.Deactivated();

        EnsureSaved(await users.ResetAccessFailedCountAsync(user));
        return new LoginResult.Success(user.Id, user.Email, user.SecurityStamp);
    }

    // Identity sets and checks the lock with the system clock, so this must use it too.
    private static LoginResult.Locked Locked(User user) => new(user.LockoutEnd!.Value - DateTime.UtcNow);

    private static void EnsureSaved(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException($"Could not save the login attempt: {result}");
    }
}
