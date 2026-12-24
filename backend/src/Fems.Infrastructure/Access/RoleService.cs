using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>Roles belong to the whole company, so only an admin with the scope All sees and changes them.</summary>
public sealed class RoleService(
    FemsDbContext db, IAccessService access, AdminGuard guard, ICurrentUser currentUser, CompanyClock clock)
    : MasterDataService<Role, RoleInput, RoleView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminRolesManage];

    protected override string EditPermission => PermissionKeys.AdminRolesManage;

    protected override Expression<Func<Role, bool>> IsActive => r => r.IsActive;

    protected override Expression<Func<Role, RoleView>> ToView => r => new RoleView(
        r.Id, r.Name, r.Description, r.Permissions.OrderBy(p => p.PermissionKey).Select(p => p.PermissionKey).ToList(),
        r.IsActive, r.RowVersion);

    protected override IQueryable<Role> InScope(DataScope scope) => OnlyWithFullScope(scope);

    protected override IQueryable<Role> Search(IQueryable<Role> roles, string text) =>
        roles.Where(r => r.Name.Contains(text) || (r.Description != null && r.Description.Contains(text)));

    protected override IOrderedQueryable<Role> Sort(IQueryable<Role> roles) => roles.OrderBy(r => r.Name);

    protected override async Task ApplyAsync(Role role, RoleInput input, CancellationToken cancellationToken)
    {
        var wanted = input.Permissions.ToHashSet();
        if (wanted.Except(PermissionKeys.All.Select(p => p.Key)).Any())
        {
            throw new RuleException(RuleCodes.UnknownReference, "permissions");
        }

        await guard.RememberAsync(cancellationToken);
        if (role.Id != 0)
        {
            await Db.Entry(role).Collection(r => r.Permissions).LoadAsync(cancellationToken);
            // Changes the version also when only the permissions change, so two admins cannot overwrite each other.
            Db.Entry(role).Property(r => r.Name).IsModified = true;

            // An inactive role gives nothing, so activating it adds all its permissions.
            var before = role.IsActive ? role.Permissions.Select(p => p.PermissionKey) : [];
            if (input.IsActive && wanted.Except(before).Any() && await IsOwnAsync(role.Id, cancellationToken))
            {
                throw new RuleException(RuleCodes.OwnRolePermissions, "permissions"); // Decision Q42.
            }
        }

        role.Name = input.Name.Trim();
        role.Description = Text.Clean(input.Description);
        role.IsActive = input.IsActive;
        foreach (var removed in role.Permissions.Where(p => !wanted.Contains(p.PermissionKey)).ToList())
        {
            role.Permissions.Remove(removed);
        }

        foreach (var added in wanted.Except(role.Permissions.Select(p => p.PermissionKey)).ToList())
        {
            role.Permissions.Add(new RolePermission { PermissionKey = added });
        }
    }

    /// <summary>Also when it starts later: the admin would only have to wait.</summary>
    private Task<bool> IsOwnAsync(long roleId, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        return Db.UserRoleAssignments.AnyAsync(
            a => a.RoleId == roleId && a.UserId == currentUser.UserId
                && a.EndedAt == null && (a.ValidTo == null || a.ValidTo >= today),
            cancellationToken);
    }

    protected override Task CheckSavedAsync(Role record, CancellationToken cancellationToken) =>
        guard.EnsureAsync(cancellationToken);
}
