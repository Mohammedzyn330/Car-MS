using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.Domain.Users;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

public sealed class AccessConfirmationService(
    FemsDbContext db, IAccessService access, ICurrentUser currentUser, CompanyClock clock) : IAccessConfirmationService
{
    public async Task<IReadOnlyList<WaitingAccess>> ListAsync(CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        var userId = currentUser.UserId!.Value;
        var names = db.Users.Select(u => new { u.Id, Name = u.Employee == null ? u.Email : u.Employee.Name });
        var roles = await (
            from assignment in WaitingRoles()
            join owner in names on assignment.UserId equals owner.Id
            join role in db.Roles on assignment.RoleId equals role.Id
            select new WaitingAccess(
                AccessRequestKind.Role, assignment.Id, owner.Name, role.Name, assignment.ScopeType,
                assignment.BranchId != null
                    ? db.Set<Branch>().Where(b => b.Id == assignment.BranchId).Select(b => b.Name).Single()
                    : db.Set<Department>().Where(d => d.Id == assignment.DepartmentId).Select(d => d.Name).SingleOrDefault(),
                assignment.ValidFrom, assignment.ValidTo,
                names.Where(n => n.Id == assignment.CreatedBy).Select(n => n.Name).SingleOrDefault(),
                assignment.CreatedAt, assignment.CreatedBy == userId,
                assignment.CreatedBy != userId && assignment.UserId != userId, assignment.RowVersion))
            .ToListAsync(cancellationToken);
        var passwords = await (
            from user in WaitingPasswords()
            join owner in names on user.Id equals owner.Id
            select new WaitingAccess(
                AccessRequestKind.Password, user.Id, owner.Name, null, null, null, null, null,
                names.Where(n => n.Id == user.PendingPasswordBy).Select(n => n.Name).SingleOrDefault(),
                user.PendingPasswordAt!.Value, user.PendingPasswordBy == userId,
                user.PendingPasswordBy != userId && user.Id != userId, user.RowVersion))
            .ToListAsync(cancellationToken);
        return [.. roles.Concat(passwords).OrderBy(w => w.AskedAt)];
    }

    public async Task DecideAsync(
        AccessRequestKind kind, long id, AccessDecisionInput input, CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        var confirm = input.Confirm!.Value;
        if (kind == AccessRequestKind.Role)
        {
            var assignment = await WaitingRoles().SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
                ?? throw new RuleException(RuleCodes.AccessAlreadyDecided);
            db.Entry(assignment).Property(a => a.RowVersion).OriginalValue = input.RowVersion!;
            if (confirm) RefuseSamePerson(assignment.CreatedBy, assignment.UserId);
            assignment.Confirmation = confirm ? AccessConfirmation.Confirmed : AccessConfirmation.Refused;
            if (!confirm) assignment.EndedAt = clock.UtcNow;
        }
        else
        {
            var user = await WaitingPasswords().SingleOrDefaultAsync(u => u.Id == id, cancellationToken)
                ?? throw new RuleException(RuleCodes.AccessAlreadyDecided);
            db.Entry(user).Property(u => u.RowVersion).OriginalValue = input.RowVersion!;
            if (confirm)
            {
                RefuseSamePerson(user.PendingPasswordBy, user.Id);
                user.SetTemporaryPassword(user.PendingPasswordHash!);
            }
            else
            {
                user.ForgetPendingPassword();
            }
        }

        await db.SaveOrExplainAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>?> ConfirmFromServerAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (user is null) return null;

        var confirmed = new List<string>();
        foreach (var assignment in await WaitingRoles().Where(a => a.UserId == user.Id).ToListAsync(cancellationToken))
        {
            assignment.Confirmation = AccessConfirmation.Confirmed;
            confirmed.Add("role " + await db.Roles.Where(r => r.Id == assignment.RoleId).Select(r => r.Name)
                .SingleAsync(cancellationToken));
        }

        if (user.PendingPasswordHash is { } hash)
        {
            user.SetTemporaryPassword(hash);
            confirmed.Add("new password");
        }

        await db.SaveOrExplainAsync(cancellationToken);
        return confirmed;
    }

    private IQueryable<UserRoleAssignment> WaitingRoles()
    {
        var today = clock.Today;
        return db.UserRoleAssignments.Where(a => a.Confirmation == AccessConfirmation.Waiting && a.EndedAt == null
            && (a.ValidTo == null || a.ValidTo >= today));
    }

    private IQueryable<User> WaitingPasswords() => db.Users.Where(u => u.PendingPasswordHash != null);

    private void RefuseSamePerson(long? askedBy, long owner)
    {
        if (currentUser.UserId == askedBy || currentUser.UserId == owner)
        {
            throw new RuleException(RuleCodes.OtherAdminNeeded);
        }
    }

    /// <summary>Like the accounts themselves: only an admin of the whole company.</summary>
    private async Task CheckAccessAsync(CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.AdminUsersManage], cancellationToken);
        if (scope is not { All: true }) throw new AccessDeniedException();
    }
}
