using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

/// <summary>Works through the services for vehicles and assignments, so their rules hold here too.</summary>
public sealed class VehicleDriverService(
    FemsDbContext db, IAccessService access, VehicleAccess vehicles, CompanyClock clock,
    IMasterDataService<VehicleInput, VehicleView> vehicleService,
    IDatedRecordService<VehicleAssignmentInput, VehicleAssignmentView> assignments) : IVehicleDriverService
{
    public async Task<PagedResult<VehicleDriverView>> ListAsync(VehicleDriverQuery query, CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.VehicleAssign], cancellationToken)
            ?? throw new AccessDeniedException();
        var records = vehicles.Editable(scope)
            .Where(v => v.Status != VehicleStatus.Inactive && v.Status != VehicleStatus.Disposed)
            .Select(v => new
            {
                Vehicle = v,
                Driver = Current().Where(a => a.VehicleId == v.Id && a.IsPrimary).Select(a => a.Employee).FirstOrDefault(),
                Suggested = db.Set<Employee>().FirstOrDefault(
                    e => v.TammDriverId != null && e.NationalId == v.TammDriverId && e.EmploymentStatus != EmploymentStatus.Left),
            });
        if (query.NeedsDriver)
        {
            records = records.Where(r => r.Driver == null || r.Driver.EmploymentStatus == EmploymentStatus.Left);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var text = query.Search.Trim();
            var plate = Vehicle.ToPlateKey(text);
            records = records.Where(r =>
                (plate != "" && r.Vehicle.PlateKey.Contains(plate))
                || (r.Vehicle.Brand + " " + r.Vehicle.Model).Contains(text)
                || r.Driver!.Name.Contains(text) || r.Driver.NameAr!.Contains(text) || r.Driver.EmployeeNo.Contains(text));
        }

        var total = await records.CountAsync(cancellationToken);
        var items = await records
            .OrderBy(r => r.Vehicle.PlateKey).ThenBy(r => r.Vehicle.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(r => new VehicleDriverView(
                r.Vehicle.Id, r.Vehicle.PlateNumber, r.Vehicle.Brand, r.Vehicle.Model, r.Vehicle.Year,
                r.Vehicle.Company == null ? null
                    : new LookupReference(r.Vehicle.Company.Id, r.Vehicle.Company.NameEn, r.Vehicle.Company.NameAr),
                new Reference(r.Vehicle.Branch!.Id, r.Vehicle.Branch.Name),
                r.Driver == null ? null
                    : new DriverReference(r.Driver.Id, r.Driver.Name, r.Driver.EmployeeNo, r.Driver.BranchId),
                r.Driver != null && r.Driver.EmploymentStatus == EmploymentStatus.Left,
                r.Suggested == null || (r.Driver != null && r.Driver.Id == r.Suggested.Id) ? null
                    : new DriverReference(r.Suggested.Id, r.Suggested.Name, r.Suggested.EmployeeNo, r.Suggested.BranchId)))
            .ToListAsync(cancellationToken);
        return new PagedResult<VehicleDriverView>(items, total);
    }

    public async Task SetAsync(long vehicleId, VehicleDriverInput input, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleAssign, cancellationToken);
        await using var transaction = await db.BeginOrJoinAsync(cancellationToken);
        await vehicles.LockAsync(vehicleId, cancellationToken);

        if (input.MoveVehicle) await MoveAsync(vehicleId, input.EmployeeId, cancellationToken);

        // The driver before, and the new one when they shared the vehicle until now.
        var ending = await Current()
            .Where(a => a.VehicleId == vehicleId && (a.IsPrimary || a.EmployeeId == input.EmployeeId))
            .Select(a => new { a.Id, a.EmployeeId, a.IsPrimary, a.RowVersion }).ToListAsync(cancellationToken);
        if (!ending.Any(a => a.IsPrimary && a.EmployeeId == input.EmployeeId))
        {
            foreach (var assignment in ending)
            {
                var end = new PeriodEndInput(null, EndNow: true, assignment.RowVersion);
                await assignments.ChangeEndAsync(vehicleId, assignment.Id, end, cancellationToken);
            }

            var typeId = await db.Set<VehicleAssignmentType>().Where(t => t.IsActive && !t.RequiresLastDay)
                .OrderBy(t => t.Id).Select(t => (long?)t.Id).FirstOrDefaultAsync(cancellationToken)
                ?? throw new RuleException(RuleCodes.UnknownReference, "assignmentTypeId");
            await assignments.AddAsync(
                vehicleId,
                new VehicleAssignmentInput(input.EmployeeId, typeId, IsPrimary: true, input.Remarks, clock.Today, null),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task MoveAsync(long vehicleId, long employeeId, CancellationToken cancellationToken)
    {
        var place = await db.Set<Employee>().Where(e => e.Id == employeeId)
            .Select(e => new { e.BranchId, e.DepartmentId }).SingleOrDefaultAsync(cancellationToken)
            ?? throw new RuleException(RuleCodes.UnknownReference, "employeeId");
        var vehicle = await db.Set<Vehicle>().AsNoTracking().SingleAsync(v => v.Id == vehicleId, cancellationToken);
        if (vehicle.BranchId == place.BranchId) return;
        await vehicleService.UpdateAsync(
            vehicleId,
            VehicleService.ToInput(vehicle) with { BranchId = place.BranchId, DepartmentId = place.DepartmentId },
            cancellationToken);
    }

    private IQueryable<VehicleAssignment> Current()
    {
        var today = clock.Today;
        return db.Set<VehicleAssignment>().Where(
            a => a.EndedAt == null && a.ValidFrom <= today && (a.ValidTo == null || a.ValidTo >= today));
    }
}
