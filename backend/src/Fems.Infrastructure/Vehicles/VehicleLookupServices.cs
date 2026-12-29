using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Vehicles;
using Fems.Domain.Common;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;

namespace Fems.Infrastructure.Vehicles;

/// <summary>The part that is the same for vehicle types, companies and assignment types. They hold for the whole company.</summary>
public abstract class VehicleLookupService<TLookup, TInput, TView>(FemsDbContext db, IAccessService access)
    : MasterDataService<TLookup, TInput, TView>(db, access)
    where TLookup : Lookup, new()
    where TInput : IMasterDataInput
{
    protected override string[] ViewPermissions => [PermissionKeys.VehicleManage];

    protected override string EditPermission => PermissionKeys.VehicleManage;

    protected override Expression<Func<TLookup, bool>> IsActive => l => l.IsActive;

    protected override IQueryable<TLookup> InScope(DataScope scope) => Db.Set<TLookup>();

    protected override IQueryable<TLookup> Editable(DataScope scope) => OnlyWithFullScope(scope);

    protected override IQueryable<TLookup> Search(IQueryable<TLookup> lookups, string text) =>
        lookups.Where(l => l.NameEn.Contains(text) || l.NameAr.Contains(text));

    protected override IOrderedQueryable<TLookup> Sort(IQueryable<TLookup> lookups) => lookups.OrderBy(l => l.NameEn);

    protected static void Apply(TLookup lookup, string nameEn, string nameAr, bool isActive)
    {
        lookup.NameEn = nameEn.Trim();
        lookup.NameAr = nameAr.Trim();
        lookup.IsActive = isActive;
    }
}

public sealed class VehicleTypeService(FemsDbContext db, IAccessService access)
    : VehicleLookupService<VehicleType, VehicleTypeInput, VehicleTypeView>(db, access)
{
    protected override Expression<Func<VehicleType, VehicleTypeView>> ToView =>
        t => new VehicleTypeView(t.Id, t.NameEn, t.NameAr, t.IsActive, t.RowVersion);

    protected override Task ApplyAsync(VehicleType type, VehicleTypeInput input, CancellationToken cancellationToken)
    {
        Apply(type, input.NameEn, input.NameAr, input.IsActive);
        return Task.CompletedTask;
    }
}

public sealed class CompanyService(FemsDbContext db, IAccessService access)
    : VehicleLookupService<Company, CompanyInput, CompanyView>(db, access)
{
    protected override Expression<Func<Company, CompanyView>> ToView =>
        c => new CompanyView(c.Id, c.NameEn, c.NameAr, c.MoiNumber, c.IsActive, c.RowVersion);

    protected override Task ApplyAsync(Company company, CompanyInput input, CancellationToken cancellationToken)
    {
        Apply(company, input.NameEn, input.NameAr, input.IsActive);
        company.MoiNumber = Text.Clean(input.MoiNumber);
        return Task.CompletedTask;
    }
}

public sealed class VehicleAssignmentTypeService(FemsDbContext db, IAccessService access)
    : VehicleLookupService<VehicleAssignmentType, VehicleAssignmentTypeInput, VehicleAssignmentTypeView>(db, access)
{
    protected override Expression<Func<VehicleAssignmentType, VehicleAssignmentTypeView>> ToView =>
        t => new VehicleAssignmentTypeView(t.Id, t.NameEn, t.NameAr, t.RequiresLastDay, t.IsActive, t.RowVersion);

    protected override Task ApplyAsync(
        VehicleAssignmentType type, VehicleAssignmentTypeInput input, CancellationToken cancellationToken)
    {
        Apply(type, input.NameEn, input.NameAr, input.IsActive);
        type.RequiresLastDay = input.RequiresLastDay;
        return Task.CompletedTask;
    }
}
