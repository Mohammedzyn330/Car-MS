using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Organization;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class EmployeeService(FemsDbContext db, IAccessService access, TimeProvider clock)
    : MasterDataService<Employee, EmployeeInput, EmployeeView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminMastersManage];

    protected override string EditPermission => PermissionKeys.AdminMastersManage;

    protected override Expression<Func<Employee, bool>> IsActive => e => e.EmploymentStatus != EmploymentStatus.Left;

    protected override Expression<Func<Employee, EmployeeView>> ToView => e => new EmployeeView(
        e.Id, e.EmployeeNo, e.Name,
        new Reference(e.Branch!.Id, e.Branch.Name), new Reference(e.Department!.Id, e.Department.Name),
        e.JobTitle, e.Mobile, e.Email, e.EmploymentStatus,
        e.ReportingManager == null ? null : new Reference(e.ReportingManager.Id, e.ReportingManager.Name),
        e.WhatsAppOptIn, e.RowVersion);

    protected override IQueryable<Employee> InScope(DataScope scope) => Db.Set<Employee>().Where(e =>
        scope.All || scope.BranchIds.Contains(e.BranchId) || scope.DepartmentIds.Contains(e.DepartmentId));

    protected override IQueryable<Employee> Search(IQueryable<Employee> employees, string text) => employees.Where(e =>
        e.EmployeeNo.Contains(text) || e.Name.Contains(text) || e.Mobile.Contains(text) || e.Email!.Contains(text));

    protected override IOrderedQueryable<Employee> Sort(IQueryable<Employee> employees) => employees.OrderBy(e => e.Name);

    protected override async Task ApplyAsync(Employee employee, EmployeeInput input, CancellationToken cancellationToken)
    {
        if (employee.Id != 0 && input.ReportingManagerId == employee.Id)
        {
            throw new RuleException(RuleCodes.OwnManager, "reportingManagerId");
        }

        var departmentFits = await Db.Set<Department>().AnyAsync(
            d => d.Id == input.DepartmentId && (d.BranchId == null || d.BranchId == input.BranchId), cancellationToken);
        if (!departmentFits) throw new RuleException(RuleCodes.DepartmentNotInBranch, "departmentId");

        employee.EmployeeNo = input.EmployeeNo.Trim();
        employee.Name = input.Name.Trim();
        employee.BranchId = input.BranchId;
        employee.DepartmentId = input.DepartmentId;
        employee.JobTitle = input.JobTitle.Trim();
        employee.Mobile = input.Mobile.Trim();
        employee.Email = Text.Clean(input.Email);
        employee.EmploymentStatus = input.EmploymentStatus;
        employee.ReportingManagerId = input.ReportingManagerId;
        employee.SetWhatsAppOptIn(input.WhatsAppOptIn, clock.GetUtcNow().UtcDateTime);
    }
}
