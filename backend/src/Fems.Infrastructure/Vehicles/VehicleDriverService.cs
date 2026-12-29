using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

/// <summary>Works through the service for assignments, so its rules hold here too.</summary>
public sealed class VehicleDriverService(
    FemsDbContext db, IAccessService access, VehicleAccess vehicles, CompanyClock clock,
    VehicleAssignmentService assignments) : IVehicleDriverService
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
                Driver = vehicles.MainDrivers().Where(a => a.VehicleId == v.Id).Select(a => a.Employee).FirstOrDefault(),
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
                r.Driver == null ? null : new Reference(r.Driver.Branch!.Id, r.Driver.Branch.Name),
                r.Driver == null ? null : new DriverReference(r.Driver.Id, r.Driver.Name, r.Driver.EmployeeNo),
                r.Driver != null && r.Driver.EmploymentStatus == EmploymentStatus.Left,
                r.Suggested == null || (r.Driver != null && r.Driver.Id == r.Suggested.Id) ? null
                    : new DriverReference(r.Suggested.Id, r.Suggested.Name, r.Suggested.EmployeeNo)))
            .ToListAsync(cancellationToken);
        return new PagedResult<VehicleDriverView>(items, total);
    }

    public async Task SetAsync(long vehicleId, VehicleDriverInput input, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleAssign, cancellationToken);
        await using var transaction = await db.BeginOrJoinAsync(cancellationToken);
        await vehicles.LockAsync(vehicleId, cancellationToken);

        // The new driver when they shared the vehicle until now, and the driver before. That one comes last: without a
        // main driver the vehicle is in no branch, so a user of one branch could not end the other.
        var ending = await vehicles.CurrentAssignments()
            .Where(a => a.VehicleId == vehicleId && (a.IsPrimary || a.EmployeeId == input.EmployeeId))
            .OrderBy(a => a.IsPrimary)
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
            await assignments.AddAfterCheckAsync(
                vehicleId,
                new VehicleAssignmentInput(input.EmployeeId, typeId, IsPrimary: true, null, clock.Today, null),
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
