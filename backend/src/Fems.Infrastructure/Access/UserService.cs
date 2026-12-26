using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Users;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Fems.Infrastructure.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>Accounts belong to the whole company, so only an admin with the scope All sees and changes them.</summary>
public sealed class UserService(
    FemsDbContext db, IAccessService access, AdminGuard guard, UserManager<User> users, CompanyClock clock,
    ICurrentUser currentUser)
    : MasterDataService<User, UserInput, UserView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminUsersManage];

    protected override string EditPermission => PermissionKeys.AdminUsersManage;

    protected override Expression<Func<User, bool>> IsActive => u => u.IsActive;

    protected override Expression<Func<User, UserView>> ToView
    {
        get
        {
            var today = clock.Today;
            var inForce = Db.UserRoleAssignments.InForce(today);
            var now = DateTime.UtcNow; // Identity sets the lock with the system clock.
            return u => new UserView(
                u.Id, u.Email,
                u.Employee == null
                    ? null
                    : new Reference(u.Employee.Id, u.Employee.Name + " (" + u.Employee.EmployeeNo + ")"),
                (from assignment in inForce
                 join role in Db.Roles on assignment.RoleId equals role.Id
                 where assignment.UserId == u.Id && role.IsActive
                 select role.Name).Distinct().OrderBy(name => name).ToList(),
                u.MustChangePassword, u.LockoutEnd != null && u.LockoutEnd > now,
                u.PendingPasswordHash != null, u.IsActive, u.RowVersion);
        }
    }

    protected override IQueryable<User> InScope(DataScope scope) => OnlyWithFullScope(scope);

    protected override IQueryable<User> Search(IQueryable<User> records, string text) => records.Where(u =>
        u.Email.Contains(text)
        || (u.Employee != null && (u.Employee.Name.Contains(text) || u.Employee.EmployeeNo.Contains(text))));

    protected override IOrderedQueryable<User> Sort(IQueryable<User> records) => records.OrderBy(u => u.Email);

    protected override async Task ApplyAsync(User user, UserInput input, CancellationToken cancellationToken)
    {
        var email = input.Email.Trim();
        var normalizedEmail = users.NormalizeEmail(email);
        if (await Db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail && u.Id != user.Id, cancellationToken))
        {
            throw new RuleException(RuleCodes.Duplicate, "email");
        }

        // Whoever has another employee sees their requests, so another admin must do it (decision Q46).
        if (user.Id != 0 && user.Id == currentUser.UserId && input.EmployeeId != user.EmployeeId)
        {
            throw new RuleException(RuleCodes.OwnEmployeeLink, "employeeId");
        }

        await guard.RememberAsync(cancellationToken);
        user.Email = email;
        user.NormalizedEmail = normalizedEmail;
        user.EmployeeId = input.EmployeeId;
        user.IsActive = input.IsActive;

        var isNew = user.Id == 0;
        if (isNew || !string.IsNullOrEmpty(input.TemporaryPassword))
        {
            var hash = await users.HashAsync(user, input.TemporaryPassword, "temporaryPassword");
            if (!isNew && await Db.HasImportantRoleAsync(user.Id, clock.Today, cancellationToken))
            {
                user.AskForPassword(hash, currentUser.UserId, clock.UtcNow); // Decision Q47.
            }
            else
            {
                user.SetTemporaryPassword(hash);
            }
        }
    }

    protected override Task CheckSavedAsync(User record, CancellationToken cancellationToken) =>
        guard.EnsureAsync(cancellationToken);
}
