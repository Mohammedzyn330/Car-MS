using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

/// <summary>
/// Imports the filled-in template (decision Q62). It saves through the same services as the screens, so the rules, the
/// permissions and the activity log are the same.
/// </summary>
public sealed class VehicleImportService(
    FemsDbContext db, IAccessService access, CompanyClock clock,
    IMasterDataService<CompanyInput, CompanyView> companies,
    IMasterDataService<VehicleTypeInput, VehicleTypeView> types,
    IMasterDataService<BranchInput, BranchView> branches,
    IMasterDataService<DepartmentInput, DepartmentView> departments,
    IMasterDataService<EmployeeInput, EmployeeView> employees,
    IMasterDataService<VehicleInput, VehicleView> vehicles,
    IDatedRecordService<VehicleAssignmentInput, VehicleAssignmentView> assignments,
    IVehicleDocumentService documents) : IVehicleImportService
{
    private static readonly string[] Needed =
    [
        PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign, PermissionKeys.VehicleDocumentsManage,
        PermissionKeys.AdminMastersManage,
    ];

    /// <summary>A row was refused while saving, after the check found nothing. Undoes the whole import.</summary>
    private sealed class RowRefusedException(ImportRow row, string heading, ImportProblem problem) : Exception
    {
        public void Explain() => row.Refuse(heading, problem);
    }

    public async Task<VehicleImportResult> ImportAsync(Stream content, bool save, CancellationToken cancellationToken)
    {
        foreach (var permission in Needed)
        {
            // The file can name any branch, so a role for one branch is not enough.
            var scope = await access.FindScopeAsync([permission], cancellationToken);
            if (scope is not { All: true }) throw new AccessDeniedException();
        }

        var plan = await VehicleImportPlan.CreateAsync(db, content, clock.Today, cancellationToken);
        var saved = false;
        if (save && plan.Issues.Count == 0)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                await SaveAsync(plan, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                saved = true;
            }
            catch (RowRefusedException refused)
            {
                refused.Explain();
            }
        }

        return new VehicleImportResult(
            saved, plan.NewVehicles.Count, plan.NewVehicles.Count(v => v.DriverNo is not null),
            plan.NewVehicles.Sum(v => v.Documents.Count), plan.NewEmployees.Count, plan.KnownEmployeesInFile,
            Names(plan.NewCompanies), Names(plan.NewTypes), Names(plan.NewBranches), Names(plan.NewDepartments),
            plan.Issues);
    }

    private async Task SaveAsync(VehicleImportPlan plan, CancellationToken cancellationToken)
    {
        // The template has one name for these. The admin can add the other language later.
        foreach (var company in plan.NewCompanies)
        {
            company.Id = (await companies.CreateAsync(new(company.Name, company.Name, true, null), cancellationToken)).Id;
        }

        foreach (var type in plan.NewTypes)
        {
            type.Id = (await types.CreateAsync(new(type.Name, type.Name, true, null), cancellationToken)).Id;
        }

        foreach (var branch in plan.NewBranches)
        {
            var input = new BranchInput(branch.Code, branch.Name, null, null, null, null, true, null);
            branch.Id = (await branches.CreateAsync(input, cancellationToken)).Id;
        }

        foreach (var department in plan.NewDepartments)
        {
            var input = new DepartmentInput(department.Code, department.Name, department.Branch?.Id, null, true, null);
            department.Id = (await departments.CreateAsync(input, cancellationToken)).Id;
        }

        var employeeIds = await SaveEmployeesAsync(plan, cancellationToken);
        var driverType = await db.Set<VehicleAssignmentType>().Where(t => t.IsActive && !t.RequiresLastDay)
            .OrderBy(t => t.Id).Select(t => (long?)t.Id).FirstOrDefaultAsync(cancellationToken);
        foreach (var vehicle in plan.NewVehicles)
        {
            await InRowAsync(vehicle.Row, "Plate number", () => SaveVehicleAsync(vehicle, employeeIds, driverType, cancellationToken));
        }
    }

    private async Task<Dictionary<string, long>> SaveEmployeesAsync(VehicleImportPlan plan, CancellationToken cancellationToken)
    {
        var ids = plan.KnownEmployees;
        var added = new List<(PlannedEmployee Planned, EmployeeInput Input, EmployeeView Saved)>();
        foreach (var employee in plan.NewEmployees)
        {
            await InRowAsync(employee.Row, "Employee number", async () =>
            {
                var input = employee.Input with { BranchId = employee.Branch.Id, DepartmentId = employee.Department.Id };
                var saved = await employees.CreateAsync(input, cancellationToken);
                ids[saved.EmployeeNo] = saved.Id;
                added.Add((employee, input, saved));
            });
        }

        // Afterwards, because a manager may stand below their employees in the file.
        foreach (var (planned, input, saved) in added.Where(a => a.Planned.ManagerNo is not null))
        {
            await InRowAsync(planned.Row, "Reports to (employee number)", () => employees.UpdateAsync(
                saved.Id, input with { ReportingManagerId = ids[planned.ManagerNo!], RowVersion = saved.RowVersion },
                cancellationToken));
        }

        return ids;
    }

    private async Task SaveVehicleAsync(
        PlannedVehicle planned, Dictionary<string, long> employeeIds, long? driverType, CancellationToken cancellationToken)
    {
        var input = planned.Input with
        {
            CompanyId = planned.Company.Id, VehicleTypeId = planned.Type.Id,
            BranchId = planned.Branch.Id, DepartmentId = planned.Department.Id,
        };
        var id = (await vehicles.CreateAsync(input, cancellationToken)).Id;
        foreach (var document in planned.Documents) await documents.AddAsync(id, document, cancellationToken);
        if (planned.DriverNo is null) return;

        // From today: the file does not say since when, and an earlier day needs a reason.
        var assignment = new VehicleAssignmentInput(
            employeeIds[planned.DriverNo], driverType ?? throw new RuleException(RuleCodes.UnknownReference, "assignmentTypeId"),
            IsPrimary: true, planned.DriverRemarks, clock.Today, null);
        await assignments.AddAsync(id, assignment, cancellationToken);
    }

    /// <summary>Someone else may have changed something since the check. The refusal then names the row.</summary>
    private async Task InRowAsync(ImportRow row, string heading, Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (RuleException e)
        {
            throw new RowRefusedException(
                row, heading, e.Code == RuleCodes.Duplicate ? ImportProblem.AlreadyInSystem : ImportProblem.Refused);
        }

        db.ChangeTracker.Clear(); // Otherwise every row makes the next one slower.
    }

    private static IReadOnlyList<string> Names(IEnumerable<ImportChoice> choices) => [.. choices.Select(c => c.Name)];
}
