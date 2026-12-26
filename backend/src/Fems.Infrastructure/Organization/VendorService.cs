using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Organization;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class VendorService(FemsDbContext db, IAccessService access)
    : MasterDataService<Vendor, VendorInput, VendorView>(db, access)
{
    // Who may see bank details must be able to find the vendor.
    protected override string[] ViewPermissions => [PermissionKeys.AdminMastersManage, PermissionKeys.VendorBankManage];

    protected override string EditPermission => PermissionKeys.AdminMastersManage;

    protected override Expression<Func<Vendor, bool>> IsActive => v => v.IsActive;

    protected override Expression<Func<Vendor, VendorView>> ToView => v => new VendorView(
        v.Id, v.Code, v.Name, v.Type, v.VatNumber, v.ContactName, v.Phone, v.Email, v.IsActive, v.RowVersion);

    // Vendors work for the whole company.
    protected override IQueryable<Vendor> InScope(DataScope scope) => Db.Set<Vendor>();

    protected override IQueryable<Vendor> Editable(DataScope scope) => OnlyWithFullScope(scope);

    protected override IQueryable<Vendor> Search(IQueryable<Vendor> vendors, string text) =>
        vendors.Where(v => v.Code.Contains(text) || v.Name.Contains(text) || v.VatNumber!.Contains(text));

    protected override IOrderedQueryable<Vendor> Sort(IQueryable<Vendor> vendors) => vendors.OrderBy(v => v.Name);

    protected override Task ApplyAsync(Vendor vendor, VendorInput input, CancellationToken cancellationToken)
    {
        vendor.Code = input.Code.Trim();
        vendor.Name = input.Name.Trim();
        vendor.Type = input.Type;
        vendor.VatNumber = Text.Clean(input.VatNumber);
        vendor.ContactName = Text.Clean(input.ContactName);
        vendor.Phone = Text.Clean(input.Phone);
        vendor.Email = Text.Clean(input.Email);
        vendor.IsActive = input.IsActive;
        return Task.CompletedTask;
    }
}
