using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Organization;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class BranchService(FemsDbContext db, IAccessService access)
    : MasterDataService<Branch, BranchInput, BranchView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminMastersManage];

    protected override string EditPermission => PermissionKeys.AdminMastersManage;

    protected override Expression<Func<Branch, bool>> IsActive => b => b.IsActive;

    protected override Expression<Func<Branch, BranchView>> ToView => b => new BranchView(
        b.Id, b.Code, b.Name, b.Address, b.Phone, b.Email,
        b.Manager == null ? null : new Reference(b.Manager.Id, b.Manager.Name), b.IsActive, b.RowVersion);

    protected override IQueryable<Branch> InScope(DataScope scope) =>
        Db.Set<Branch>().Where(b => scope.All || scope.BranchIds.Contains(b.Id));

    protected override IQueryable<Branch> Search(IQueryable<Branch> branches, string text) =>
        branches.Where(b => b.Code.Contains(text) || b.Name.Contains(text));

    protected override IOrderedQueryable<Branch> Sort(IQueryable<Branch> branches) => branches.OrderBy(b => b.Name);

    protected override Task ApplyAsync(Branch branch, BranchInput input, CancellationToken cancellationToken)
    {
        branch.Code = input.Code.Trim();
        branch.Name = input.Name.Trim();
        branch.Address = Text.Clean(input.Address);
        branch.Phone = Text.Clean(input.Phone);
        branch.Email = Text.Clean(input.Email);
        branch.ManagerEmployeeId = input.ManagerId;
        branch.IsActive = input.IsActive;
        return Task.CompletedTask;
    }
}
