using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

public sealed class VehicleService(FemsDbContext db, IAccessService access, VehicleAccess vehicles, CompanyClock clock)
    : MasterDataService<Vehicle, VehicleInput, VehicleView>(db, access)
{
    protected override string[] ViewPermissions => VehicleAccess.ViewPermissions;

    protected override string EditPermission => PermissionKeys.VehicleManage;

    protected override Expression<Func<Vehicle, bool>> IsActive =>
        v => v.Status != VehicleStatus.Inactive && v.Status != VehicleStatus.Disposed;

    protected override Expression<Func<Vehicle, VehicleView>> ToView
    {
        get
        {
            var today = clock.Today;
            return v => new VehicleView(
                v.Id, v.VehicleNo, v.PlateNumber, v.Brand, v.Model, v.Year, v.Color, v.Vin, v.SequenceNumber,
                new LookupReference(v.VehicleType!.Id, v.VehicleType.NameEn, v.VehicleType.NameAr),
                v.Company == null ? null : new LookupReference(v.Company.Id, v.Company.NameEn, v.Company.NameAr),
                new Reference(v.Branch!.Id, v.Branch.Name), new Reference(v.Department!.Id, v.Department.Name),
                v.Ownership, v.Status, v.LatestOdometer, v.LatestOdometerDate,
                Db.Set<VehicleDocument>().Any(d => d.VehicleId == v.Id && d.IsCurrent && d.ExpiryDate < today),
                v.PhotoFileId, v.RowVersion);
        }
    }

    protected override IQueryable<Vehicle> InScope(DataScope scope) => vehicles.Visible(scope);

    protected override IQueryable<Vehicle> Editable(DataScope scope) => vehicles.Editable(scope);

    protected override IQueryable<Vehicle> Search(IQueryable<Vehicle> records, string text)
    {
        var plate = Vehicle.ToPlateKey(text);
        return records.Where(v =>
            (plate != "" && v.PlateKey.Contains(plate)) || v.VehicleNo.Contains(text) || v.Vin!.Contains(text) || v.SequenceNumber!.Contains(text)
            || (v.Brand + " " + v.Model).Contains(text)
            || v.Company!.NameEn.Contains(text) || v.Company.NameAr.Contains(text));
    }

    protected override IOrderedQueryable<Vehicle> Sort(IQueryable<Vehicle> records) =>
        records.OrderBy(v => v.Brand).ThenBy(v => v.Model).ThenBy(v => v.PlateKey);

    protected override async Task ApplyAsync(Vehicle vehicle, VehicleInput input, CancellationToken cancellationToken)
    {
        vehicle.SetPlate(input.PlateNumber);
        if (vehicle.PlateKey == "") throw new RuleException(RuleCodes.InvalidPlate, "plateNumber");
        if (input.LatestOdometer is not null && input.LatestOdometerDate is null)
        {
            throw new RuleException(RuleCodes.OdometerDateNeeded, "latestOdometerDate");
        }

        if (input.LatestOdometerDate > clock.Today) throw new RuleException(RuleCodes.DateInFuture, "latestOdometerDate");

        // A type that was switched off stays on the vehicles that have it.
        var typeFits = input.VehicleTypeId == vehicle.VehicleTypeId || await Db.Set<VehicleType>().AnyAsync(
            t => t.Id == input.VehicleTypeId && t.IsActive, cancellationToken);
        if (!typeFits) throw new RuleException(RuleCodes.UnknownReference, "vehicleTypeId");

        var companyFits = input.CompanyId == (vehicle.CompanyId ?? 0) || await Db.Set<Company>().AnyAsync(
            c => c.Id == input.CompanyId && c.IsActive, cancellationToken);
        if (!companyFits) throw new RuleException(RuleCodes.UnknownReference, "companyId");

        var departmentFits = await Db.Set<Department>().AnyAsync(
            d => d.Id == input.DepartmentId && (d.BranchId == null || d.BranchId == input.BranchId), cancellationToken);
        if (!departmentFits) throw new RuleException(RuleCodes.DepartmentNotInBranch, "departmentId");

        vehicle.Brand = input.Brand.Trim();
        vehicle.Model = input.Model.Trim();
        vehicle.Year = input.Year;
        vehicle.Color = Text.Clean(input.Color);
        vehicle.Vin = Text.Clean(input.Vin)?.ToUpperInvariant();
        vehicle.SequenceNumber = Text.Clean(input.SequenceNumber);
        vehicle.VehicleTypeId = input.VehicleTypeId;
        vehicle.CompanyId = input.CompanyId == 0 ? null : input.CompanyId; // 0 only for a vehicle from before there were companies.
        vehicle.BranchId = input.BranchId;
        vehicle.DepartmentId = input.DepartmentId;
        vehicle.Ownership = input.Ownership;
        vehicle.Status = input.Status;
        vehicle.LatestOdometer = input.LatestOdometer;
        vehicle.LatestOdometerDate = input.LatestOdometer is null ? null : input.LatestOdometerDate;
    }

    /// <summary>The vehicle as it is, for a change of a few fields through the same rules as the form.</summary>
    internal static VehicleInput ToInput(Vehicle v) => new(
        v.PlateNumber, v.Brand, v.Model, v.Year, v.Color, v.Vin, v.SequenceNumber, v.VehicleTypeId, v.CompanyId ?? 0, v.BranchId,
        v.DepartmentId, v.Ownership, v.Status, v.LatestOdometer, v.LatestOdometerDate, v.RowVersion);

    /// <summary>The vehicle row is locked now, so nobody can add an assignment at the same moment.</summary>
    protected override async Task CheckSavedAsync(Vehicle vehicle, CancellationToken cancellationToken)
    {
        if (vehicle.Status != VehicleStatus.Disposed) return;

        var today = clock.Today;
        var stillAssigned = await Db.Set<VehicleAssignment>().AnyAsync(
            a => a.VehicleId == vehicle.Id && a.EndedAt == null && (a.ValidTo == null || a.ValidTo >= today),
            cancellationToken);
        if (stillAssigned) throw new RuleException(RuleCodes.VehicleStillAssigned, "status");
    }
}
