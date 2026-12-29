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

namespace Fems.Infrastructure.Organization;

public sealed class EmployeeService(FemsDbContext db, IAccessService access, TimeProvider clock)
    : MasterDataService<Employee, EmployeeInput, EmployeeView>(db, access)
{
    protected override string[] ViewPermissions => [PermissionKeys.AdminMastersManage];

    protected override string EditPermission => PermissionKeys.AdminMastersManage;

    protected override Expression<Func<Employee, bool>> IsActive => e => e.EmploymentStatus != EmploymentStatus.Left;

    protected override Expression<Func<Employee, EmployeeView>> ToView => e => new EmployeeView(
        e.Id, e.EmployeeNo, e.Name, e.NameAr, e.NationalId,
        e.Company == null ? null : new LookupReference(e.Company.Id, e.Company.NameEn, e.Company.NameAr),
        new Reference(e.Branch!.Id, e.Branch.Name), new Reference(e.Department!.Id, e.Department.Name),
        e.JobTitle, e.Mobile, e.Email, e.EmploymentStatus,
        e.ReportingManager == null ? null : new Reference(e.ReportingManager.Id, e.ReportingManager.Name),
        e.WhatsAppOptIn, e.RowVersion);

    protected override IQueryable<Employee> InScope(DataScope scope) => Db.Set<Employee>().Where(e =>
        scope.All || scope.BranchIds.Contains(e.BranchId) || scope.DepartmentIds.Contains(e.DepartmentId));

    protected override IQueryable<Employee> Search(IQueryable<Employee> employees, string text) => employees.Where(e =>
        e.EmployeeNo.Contains(text) || e.Name.Contains(text) || e.NameAr!.Contains(text) || e.NationalId == text || e.Mobile.Contains(text) || e.Email!.Contains(text));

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

        var companyFits = input.CompanyId == employee.CompanyId || await Db.Set<Company>().AnyAsync(
            c => c.Id == input.CompanyId && c.IsActive, cancellationToken);
        if (!companyFits) throw new RuleException(RuleCodes.UnknownReference, "companyId");

        var number = Text.Clean(input.EmployeeNo);
        if (employee.Id == 0) employee.EmployeeNo = number ?? await NextNumberAsync(cancellationToken);
        else if (number is not null && number != employee.EmployeeNo) throw new RuleException(RuleCodes.EmployeeNoFixed, "employeeNo");

        employee.Name = input.Name.Trim();
        employee.NameAr = Text.Clean(input.NameAr);
        employee.NationalId = Text.Clean(input.NationalId);
        employee.CompanyId = input.CompanyId;
        employee.BranchId = input.BranchId;
        employee.DepartmentId = input.DepartmentId;
        employee.JobTitle = input.JobTitle.Trim();
        employee.Mobile = input.Mobile.Trim();
        employee.Email = Text.Clean(input.Email);
        employee.EmploymentStatus = input.EmploymentStatus;
        employee.ReportingManagerId = input.ReportingManagerId;
        employee.SetWhatsAppOptIn(input.WhatsAppOptIn, clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>EMP-0001 and on, one series for all companies (decision Q63). A number that was not saved is skipped.</summary>
    private async Task<string> NextNumberAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var next = await Db.Database.SqlQuery<long>($"SELECT NEXT VALUE FOR EmployeeNumbers AS Value").ToListAsync(cancellationToken);
            var number = $"EMP-{next[0]:0000}";
            // Someone may have typed this one by hand.
            if (!await Db.Set<Employee>().AnyAsync(e => e.EmployeeNo == number, cancellationToken)) return number;
        }
    }
}
