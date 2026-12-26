using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

/// <summary>Which vehicles the signed-in user may see and work with.</summary>
public sealed class VehicleAccess(FemsDbContext db, IAccessService access, ICurrentUser currentUser, CompanyClock clock)
{
    /// <summary>Everyone who works with vehicles may also see them.</summary>
    public static string[] ViewPermissions =>
    [
        PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
        PermissionKeys.VehicleDocumentsManage,
    ];

    /// <summary>Vehicles of the user's branches and departments. The scope Own gives no right to change anything.</summary>
    public IQueryable<Vehicle> Editable(DataScope scope) => db.Set<Vehicle>().Where(v =>
        scope.All || scope.BranchIds.Contains(v.BranchId) || scope.DepartmentIds.Contains(v.DepartmentId));

    /// <summary>Also the vehicles that are assigned to the user today, when the scope is Own.</summary>
    public IQueryable<Vehicle> Visible(DataScope scope)
    {
        if (!scope.Own) return Editable(scope);

        var (userId, today) = (currentUser.UserId, clock.Today);
        return db.Set<Vehicle>().Where(v =>
            scope.All || scope.BranchIds.Contains(v.BranchId) || scope.DepartmentIds.Contains(v.DepartmentId)
            || db.Set<VehicleAssignment>().Any(a =>
                a.VehicleId == v.Id && a.EndedAt == null
                && a.ValidFrom <= today && (a.ValidTo == null || a.ValidTo >= today)
                && db.Users.Any(u => u.Id == userId && u.EmployeeId == a.EmployeeId)));
    }

    public async Task EnsureVisibleAsync(long vehicleId, CancellationToken cancellationToken) =>
        await EnsureAsync(Visible(await ScopeAsync(ViewPermissions, cancellationToken)), vehicleId, cancellationToken);

    /// <summary>Throws when the user may not do this with the vehicle, or it does not exist.</summary>
    public async Task EnsureEditableAsync(long vehicleId, string permission, CancellationToken cancellationToken) =>
        await EnsureAsync(Editable(await ScopeAsync([permission], cancellationToken)), vehicleId, cancellationToken);

    /// <summary>
    /// Makes other changes to this vehicle's records wait until the transaction ends, so two people who save at the
    /// same moment cannot both pass a check.
    /// </summary>
    public Task LockAsync(long vehicleId, CancellationToken cancellationToken) => db.Database.ExecuteSqlAsync(
        $"SELECT Id FROM Vehicles WITH (UPDLOCK, HOLDLOCK) WHERE Id = {vehicleId}", cancellationToken);

    private async Task<DataScope> ScopeAsync(string[] permissions, CancellationToken cancellationToken) =>
        await access.FindScopeAsync(permissions, cancellationToken) ?? throw new AccessDeniedException();

    private static async Task EnsureAsync(IQueryable<Vehicle> vehicles, long id, CancellationToken cancellationToken)
    {
        if (!await vehicles.AnyAsync(v => v.Id == id, cancellationToken)) throw new NotFoundException();
    }
}
