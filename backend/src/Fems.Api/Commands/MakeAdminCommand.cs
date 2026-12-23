using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Api.Commands;

/// <summary>Gives a user the admin role from the server's command line. Needed for the first admin.</summary>
public static class MakeAdminCommand
{
    public const string Name = "make-admin";

    public static async Task<int> RunAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FemsDbContext>();
        var normalizedEmail = email.Trim().ToUpperInvariant();

        var userId = await db.Users.Where(u => u.NormalizedEmail == normalizedEmail)
            .Select(u => (long?)u.Id).SingleOrDefaultAsync();
        // The admin may have renamed the role, so look for what it can do.
        var role = await db.Roles
            .Where(r => r.IsActive
                && r.Permissions.Any(p => p.PermissionKey == PermissionKeys.AdminUsersManage)
                && r.Permissions.Any(p => p.PermissionKey == PermissionKeys.AdminRolesManage))
            .OrderBy(r => r.Id).FirstOrDefaultAsync();
        if (userId is null || role is null)
        {
            Console.Error.WriteLine(userId is null ? $"There is no user {email}." : "There is no active admin role.");
            return 1;
        }

        db.Add(new UserRoleAssignment
        {
            UserId = userId.Value,
            RoleId = role.Id,
            ScopeType = ScopeType.All,
            ValidFrom = scope.ServiceProvider.GetRequiredService<CompanyClock>().Today,
        });
        await db.SaveChangesAsync();
        Console.WriteLine($"{email} now has the role {role.Name}.");
        return 0;
    }
}
