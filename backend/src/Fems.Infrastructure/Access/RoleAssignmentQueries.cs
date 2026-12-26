using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>The one place that says when a role of a user counts. Everything that gives access must use it.</summary>
internal static class RoleAssignmentQueries
{
    /// <summary>On this day, not ended, and not waiting for a second admin or refused.</summary>
    public static IQueryable<UserRoleAssignment> InForce(
        this IQueryable<UserRoleAssignment> assignments, DateOnly today) =>
        assignments.Where(a => a.EndedAt == null && a.ValidFrom <= today && (a.ValidTo == null || a.ValidTo >= today)
            && (a.Confirmation == null || a.Confirmation == AccessConfirmation.Confirmed));

    /// <summary>Can approve, pay or administer (decision Q47).</summary>
    public static Task<bool> IsImportantAsync(this FemsDbContext db, long roleId, CancellationToken cancellationToken) =>
        db.Set<RolePermission>().AnyAsync(
            p => p.RoleId == roleId && PermissionKeys.Important.Contains(p.PermissionKey), cancellationToken);

    /// <summary>Also when the role starts later, is still waiting or is switched off: it may work soon.</summary>
    public static Task<bool> HasImportantRoleAsync(
        this FemsDbContext db, long userId, DateOnly today, CancellationToken cancellationToken) =>
        db.UserRoleAssignments.AnyAsync(
            a => a.UserId == userId && a.EndedAt == null && (a.ValidTo == null || a.ValidTo >= today)
                && db.Set<RolePermission>().Any(
                    p => p.RoleId == a.RoleId && PermissionKeys.Important.Contains(p.PermissionKey)),
            cancellationToken);
}
