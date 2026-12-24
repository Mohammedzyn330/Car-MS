using System.Text.RegularExpressions;
using Fems.Application.Common;
using Fems.Application.Users;
using Fems.Domain.Audit;
using Fems.Domain.Users;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Fems.Infrastructure.Users;

public sealed partial class LoginService(
    FemsDbContext db,
    UserManager<User> users,
    IPasswordHasher<User> hasher,
    CompanyClock clock,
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

        var result = user is null
            ? await UnknownEmailAsync(email, password, cancellationToken)
            : await CheckAsync(user, password, cancellationToken);
        if (result is LoginResult.Success) await RecordAsync(AuditAction.SignedIn, user!, null, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<LoginResult> ChangePasswordAsync(
        long userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var user = await db.Users
            .FromSql($"SELECT * FROM Users WITH (UPDLOCK) WHERE Id = {userId}")
            .SingleAsync(cancellationToken);

        var result = await CheckAsync(user, currentPassword, cancellationToken);
        if (result is LoginResult.Success)
        {
            if (newPassword == currentPassword) throw new RuleException(RuleCodes.SamePassword, "newPassword");
            await users.SetPasswordAsync(user, newPassword, "newPassword");
            user.MustChangePassword = false;
            await db.SaveOrExplainAsync(cancellationToken);
            result = Success(user);
        }

        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public Task<string?> FindSessionEmailAsync(
        long userId, string securityStamp, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.Id == userId && u.IsActive && u.SecurityStamp == securityStamp)
            .Select(u => u.Email)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<UserProfile> GetProfileAsync(long userId, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        return db.Users
            .Where(u => u.Id == userId)
            .Select(u => new UserProfile(
                u.Employee == null ? null : u.Employee.Name,
                u.PreferredLanguage,
                (from assignment in db.UserRoleAssignments
                 join role in db.Roles on assignment.RoleId equals role.Id
                 where assignment.UserId == u.Id && role.IsActive
                     && assignment.EndedAt == null && assignment.ValidFrom <= today
                     && (assignment.ValidTo == null || assignment.ValidTo >= today)
                 select role.Name).Distinct().OrderBy(name => name).ToList()))
            .SingleAsync(cancellationToken);
    }

    public async Task SetLanguageAsync(long userId, string language, CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleAsync(u => u.Id == userId, cancellationToken);
        user.PreferredLanguage = language;
        await db.SaveOrExplainAsync(cancellationToken);
    }

    public async Task RecordLogoutAsync(long userId, CancellationToken cancellationToken) => await RecordAsync(
        AuditAction.SignedOut, await db.Users.SingleAsync(u => u.Id == userId, cancellationToken), null, cancellationToken);

    /// <param name="reason">Why it failed. The answer to the user says less.</param>
    private async Task RecordAsync(AuditAction action, User user, string? reason, CancellationToken cancellationToken)
    {
        db.Add(new AuditLog
        {
            // Someone with a wrong password may be anybody.
            UserId = action == AuditAction.SignInFailed ? null : user.Id,
            Action = action, EntityType = nameof(User), EntityId = user.Id == 0 ? null : user.Id, EntityName = Text.Clean(user.Email),
            NewValues = reason is null ? null : $$"""{"Reason":"{{reason}}"}""",
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<LoginResult> UnknownEmailAsync(string email, string password, CancellationToken cancellationToken)
    {
        // Take as long as a real check, so the response time does not show which emails exist.
        // People sometimes type their password here, so the log only keeps what is clearly an email address.
        var nobody = new User { Email = EmailAddress().IsMatch(email.Trim()) ? email.Trim() : "" };
        hasher.HashPassword(nobody, password);
        await RecordAsync(AuditAction.SignInFailed, nobody, "UnknownEmail", cancellationToken);
        return new LoginResult.InvalidCredentials();
    }

    private async Task<LoginResult> CheckAsync(User user, string password, CancellationToken cancellationToken)
    {
        if (await users.IsLockedOutAsync(user))
        {
            await RecordAsync(AuditAction.SignInFailed, user, "Locked", cancellationToken);
            return Locked(user);
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            EnsureSaved(await users.AccessFailedAsync(user));
            var isLocked = await users.IsLockedOutAsync(user);
            await RecordAsync(
                AuditAction.SignInFailed, user, isLocked ? "TooManyTries" : "WrongPassword", cancellationToken);
            if (!isLocked) return new LoginResult.InvalidCredentials();

            logger.LogWarning("User {UserId} is locked after too many wrong passwords", user.Id);
            return Locked(user);
        }

        if (!user.IsActive)
        {
            await RecordAsync(AuditAction.SignInFailed, user, "Inactive", cancellationToken);
            return new LoginResult.Deactivated();
        }

        EnsureSaved(await users.ResetAccessFailedCountAsync(user));
        return Success(user);
    }

    private static LoginResult.Success Success(User user) =>
        new(user.Id, user.Email, user.SecurityStamp, user.MustChangePassword);

    // Identity sets and checks the lock with the system clock, so this must use it too.
    private static LoginResult.Locked Locked(User user) => new(user.LockoutEnd!.Value - DateTime.UtcNow);

    private static void EnsureSaved(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException($"Could not save the login attempt: {result}");
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[A-Za-z]{2,}$")]
    private static partial Regex EmailAddress();
}
