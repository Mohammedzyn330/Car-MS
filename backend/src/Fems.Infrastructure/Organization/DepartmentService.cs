using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Organization;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class DepartmentService(FemsDbContext db, IAccessService access)
    : MasterDataService<Department, DepartmentInput, DepartmentView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminMastersManage];

    protected override string EditPermission => PermissionKeys.AdminMastersManage;

    protected override Expression<Func<Department, bool>> IsActive => d => d.IsActive;

    protected override Expression<Func<Department, DepartmentView>> ToView => d => new DepartmentView(
        d.Id, d.Code, d.Name,
        d.Branch == null ? null : new Reference(d.Branch.Id, d.Branch.Name),
        d.Manager == null ? null : new Reference(d.Manager.Id, d.Manager.Name), d.IsActive, d.RowVersion);

    protected override IQueryable<Department> InScope(DataScope scope) => Db.Set<Department>().Where(d =>
        scope.All
        || scope.DepartmentIds.Contains(d.Id)
        || (d.BranchId != null && scope.BranchIds.Contains(d.BranchId.Value)));

    protected override IQueryable<Department> Search(IQueryable<Department> departments, string text) =>
        departments.Where(d => d.Code.Contains(text) || d.Name.Contains(text));

    protected override IOrderedQueryable<Department> Sort(IQueryable<Department> departments) =>
        departments.OrderBy(d => d.Name);

    protected override async Task ApplyAsync(
        Department department, DepartmentInput input, CancellationToken cancellationToken)
    {
        var hasEmployeesElsewhere = input.BranchId is { } branchId && await Db.Set<Employee>().AnyAsync(
            e => e.DepartmentId == department.Id && e.BranchId != branchId
                && e.EmploymentStatus != EmploymentStatus.Left, cancellationToken);
        if (hasEmployeesElsewhere) throw new RuleException(RuleCodes.DepartmentNotInBranch, "branchId");

        department.Code = input.Code.Trim();
        department.Name = input.Name.Trim();
        department.BranchId = input.BranchId;
        department.ManagerEmployeeId = input.ManagerId;
        department.IsActive = input.IsActive;
    }
}
