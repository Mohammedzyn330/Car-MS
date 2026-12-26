using Fems.Application.Access;
using Fems.Domain.Access;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Persistence;

/// <summary>Runs with every database update.</summary>
internal static class AccessSeeder
{
    public static void Seed(DbContext db)
    {
        CopyPermissions(db);
        if (!db.Set<Role>().Any()) AddStarterRoles(db); // Never touches roles the admin may have changed.
        db.SaveChanges();
    }

    private static void CopyPermissions(DbContext db)
    {
        var existing = db.Set<Permission>().ToDictionary(p => p.Key);
        foreach (var info in PermissionKeys.All)
        {
            if (existing.TryGetValue(info.Key, out var permission))
            {
                permission.Module = info.Module;
                permission.Description = info.Description;
            }
            else
            {
                db.Add(new Permission { Key = info.Key, Module = info.Module, Description = info.Description });
            }
        }
    }

    private static void AddStarterRoles(DbContext db) => db.AddRange(StarterRoles.All.Select(role => new Role
    {
        Name = role.Name,
        IsSystemSeeded = true,
        Permissions = [.. role.Permissions.Select(key => new RolePermission { PermissionKey = key })],
    }));
}
