using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>
/// Refuses a change that would leave nobody who can manage users and roles, because then nobody could repair it
/// from the screens. Call Remember before the change and Ensure after saving it, before the commit.
/// </summary>
public sealed class AdminGuard(FemsDbContext db, CompanyClock clock)
{
    private bool _hadAdmin;

    public async Task RememberAsync(CancellationToken cancellationToken) =>
        _hadAdmin = await HasAdminAsync(cancellationToken);

    public async Task EnsureAsync(CancellationToken cancellationToken)
    {
        if (_hadAdmin && !await HasAdminAsync(cancellationToken)) throw new RuleException(RuleCodes.LastAdmin);
    }

    /// <summary>An active user who may manage all users and all roles, without a last day.</summary>
    private Task<bool> HasAdminAsync(CancellationToken cancellationToken)
    {
        var userAdmins = HoldersOf(PermissionKeys.AdminUsersManage);
        var roleAdmins = HoldersOf(PermissionKeys.AdminRolesManage);
        return db.Users.AnyAsync(
            u => u.IsActive && userAdmins.Contains(u.Id) && roleAdmins.Contains(u.Id), cancellationToken);
    }

    private IQueryable<long> HoldersOf(string permission)
    {
        var today = clock.Today;
        return
            from assignment in db.UserRoleAssignments
            join role in db.Roles on assignment.RoleId equals role.Id
            where assignment.ScopeType == ScopeType.All
                && assignment.EndedAt == null && assignment.ValidFrom <= today && assignment.ValidTo == null
                && role.IsActive && role.Permissions.Any(p => p.PermissionKey == permission)
            select assignment.UserId;
    }
}
