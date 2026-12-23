using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>One instance per request, so the database is asked once per request and changes work at the next one.</summary>
public sealed class AccessService(FemsDbContext db, ICurrentUser currentUser, CompanyClock clock) : IAccessService
{
    private List<Grant>? _grants;

    public async Task<DataScope?> FindScopeAsync(IReadOnlyCollection<string> anyOf, CancellationToken cancellationToken)
    {
        _grants ??= await LoadGrantsAsync(cancellationToken);
        var grants = _grants.Where(g => anyOf.Contains(g.PermissionKey)).ToList();
        return grants.Count == 0 ? null : DataScope.From(grants);
    }

    public async Task<IReadOnlyList<string>> ListPermissionsAsync(CancellationToken cancellationToken)
    {
        _grants ??= await LoadGrantsAsync(cancellationToken);
        return [.. _grants.Select(g => g.PermissionKey).Distinct().Order()];
    }

    private async Task<List<Grant>> LoadGrantsAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId) return [];

        var today = clock.Today;
        return await (
            from assignment in db.UserRoleAssignments
            join role in db.Roles on assignment.RoleId equals role.Id
            join user in db.Users on assignment.UserId equals user.Id
            from permission in role.Permissions
            where assignment.UserId == userId
                && !user.MustChangePassword // Until then the user may do nothing else.
                && assignment.EndedAt == null
                && assignment.ValidFrom <= today
                && (assignment.ValidTo == null || assignment.ValidTo >= today)
                && role.IsActive
            select new Grant(
                permission.PermissionKey, assignment.ScopeType, assignment.BranchId, assignment.DepartmentId))
            .ToListAsync(cancellationToken);
    }
}
