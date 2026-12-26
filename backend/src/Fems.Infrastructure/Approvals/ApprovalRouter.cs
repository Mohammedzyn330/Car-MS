using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Infrastructure.Expenses;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Approvals;

/// <summary>Finds the route of a request that is being sent, and who approves each step.</summary>
public sealed class ApprovalRouter(FemsDbContext db, ICurrentUser currentUser, CompanyClock clock)
{
    /// <summary>Adds the route to the context. The caller saves it together with the request.</summary>
    public async Task AddRouteAsync(ExpenseRequest request, int versionNo, CancellationToken cancellationToken)
    {
        var employee = await db.Set<Employee>().AsNoTracking()
            .SingleAsync(e => e.Id == request.RequesterEmployeeId, cancellationToken);
        var groupId = await db.Set<ExpenseCategory>().Where(c => c.Id == request.CategoryId).Select(c => c.ParentId)
            .SingleAsync(cancellationToken);
        var amount = request.TotalAmount!.Value;

        var rules = await db.Set<ApprovalWorkflow>().Where(w => w.IsCurrent && w.IsActive).SelectMany(w => w.Rules)
            .AsNoTracking().ToListAsync(cancellationToken);
        var rule = ApprovalRouting.Choose(rules, new RoutedRequest(
                amount, request.RequestType, employee.BranchId, employee.DepartmentId, request.CategoryId!.Value, groupId))
            ?? throw new RuleException(RuleCodes.NoRoute);
        var steps = await db.Set<ApprovalWorkflowStep>().AsNoTracking().Where(s => s.WorkflowId == rule.WorkflowId)
            .ToListAsync(cancellationToken);

        var holders = await HoldersAsync(employee, cancellationToken);
        var own = await OwnUserIdsAsync(request, cancellationToken);
        var managers = await ManagersAsync(employee, cancellationToken);
        var plan = ApprovalRouting.Plan(
                steps.Select(s => Resolve(s, employee, holders, own, managers)), amount,
                await BackupsAsync(holders, own, cancellationToken))
            ?? throw new RuleException(RuleCodes.NoApprover);

        db.Add(new ApprovalRouteSnapshot
        {
            RequestId = request.Id,
            RequestVersionNo = versionNo,
            WorkflowId = rule.WorkflowId,
            BranchId = employee.BranchId,
            DepartmentId = employee.DepartmentId,
            Steps =
            [
                .. plan.Select((planned, index) => new ApprovalStep
                {
                    StepOrder = index + 1,
                    WorkflowStepId = planned.Step.Id,
                    State = planned.State,
                    ByBackup = planned.ByBackup,
                    Approvers = [.. planned.Approvers.Select(id => new ApprovalStepApprover { UserId = id })],
                }),
            ],
        });
    }

    /// <summary>
    /// The route of a corrected request. After a change of the amount, vehicle or category it starts again; otherwise
    /// what was approved stays approved, and it goes on with the step that sent it back (decision Q19).
    /// </summary>
    public async Task AddRouteAgainAsync(ExpenseRequest request, CancellationToken cancellationToken)
    {
        var old = await db.Set<ApprovalRouteSnapshot>().AsNoTracking().Include(r => r.Steps).ThenInclude(s => s.Approvers)
            .SingleAsync(r => r.RequestId == request.Id && r.RequestVersionNo == request.CurrentVersion, cancellationToken);
        var sent = await db.Set<ExpenseRequestVersion>().AsNoTracking()
            .SingleAsync(v => v.RequestId == request.Id && v.VersionNo == request.CurrentVersion, cancellationToken);
        var returnedBy = old.Steps.Single(s => s.State == ApprovalStepState.Active);
        db.Add(new ApprovalHistory
        {
            RequestId = request.Id,
            StepId = returnedBy.Id,
            StepOrder = returnedBy.StepOrder,
            ActorUserId = currentUser.UserId!.Value,
            Action = ApprovalAction.Resubmit,
            FromStatus = RequestStatus.CorrectionRequired,
            ToStatus = RequestStatus.Resubmitted,
        });

        if (SentContent.Read(sent).NeedsNewApproval(request))
        {
            await AddRouteAsync(request, request.CurrentVersion + 1, cancellationToken);
            return;
        }

        db.Add(new ApprovalRouteSnapshot
        {
            RequestId = request.Id,
            RequestVersionNo = request.CurrentVersion + 1,
            WorkflowId = old.WorkflowId,
            BranchId = old.BranchId,
            DepartmentId = old.DepartmentId,
            Steps =
            [
                .. old.Steps.Select(s => new ApprovalStep
                {
                    StepOrder = s.StepOrder,
                    WorkflowStepId = s.WorkflowStepId,
                    State = s.State,
                    ByBackup = s.ByBackup,
                    Approvers = [.. s.Approvers.Select(a => new ApprovalStepApprover { UserId = a.UserId })],
                }),
            ],
        });
    }

    private static StepApprovers Resolve(
        ApprovalWorkflowStep step, Employee requester, IReadOnlyList<Holder> holders, IReadOnlySet<long> own,
        Managers managers)
    {
        if (step.ApproverType == ApproverType.Role)
        {
            var withRole = holders.Where(h => h.RoleId == step.RoleId && step.ScopeRule switch
            {
                ApproverScope.SameBranch => h.BranchId == requester.BranchId,
                ApproverScope.SameDepartment => h.DepartmentId == requester.DepartmentId,
                _ => true,
            }).Select(h => h.UserId).Distinct().ToList();
            return new StepApprovers(step, withRole.Any(own.Contains), withRole);
        }

        var named = step.ApproverType switch
        {
            ApproverType.SpecificUser => step.UserId,
            ApproverType.RequesterManager => managers.Reporting,
            ApproverType.DepartmentManager => managers.Department,
            ApproverType.BranchManager => managers.Branch,
            _ => throw new InvalidOperationException($"Unknown approver type {step.ApproverType}."),
        };
        // Their own request goes up a level, also when a manager has no permission to approve.
        return named is { } id && own.Contains(id)
            ? new StepApprovers(step, true, [])
            : new StepApprovers(step, false, [.. holders.Select(h => h.UserId).Where(h => h == named).Distinct()]);
    }

    /// <summary>Everyone who may approve something of this employee today, once per role that allows it.</summary>
    private Task<List<Holder>> HoldersAsync(Employee requester, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        return (
            from assignment in db.UserRoleAssignments
            join role in db.Roles on assignment.RoleId equals role.Id
            join user in db.Users on assignment.UserId equals user.Id
            where assignment.EndedAt == null && assignment.ValidFrom <= today
                && (assignment.ValidTo == null || assignment.ValidTo >= today)
                && role.IsActive && role.Permissions.Any(p => p.PermissionKey == PermissionKeys.ExpenseApprove)
                && user.IsActive
                && (user.Employee == null || user.Employee.EmploymentStatus != EmploymentStatus.Left)
                && (assignment.ScopeType == ScopeType.All
                    || (assignment.ScopeType == ScopeType.Branch && assignment.BranchId == requester.BranchId)
                    || (assignment.ScopeType == ScopeType.Department
                        && assignment.DepartmentId == requester.DepartmentId))
            select new Holder(
                user.Id, role.Id, user.Employee == null ? null : user.Employee.BranchId,
                user.Employee == null ? null : user.Employee.DepartmentId))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The logins that may not approve this request: of the employee who gets the money, of the employee who used the
    /// vehicle, and the login that made or sends the request.
    /// </summary>
    private async Task<IReadOnlySet<long>> OwnUserIdsAsync(ExpenseRequest request, CancellationToken cancellationToken) =>
        (await db.Users.Where(u => u.Id == currentUser.UserId || u.Id == request.CreatedBy
                || u.EmployeeId == request.RequesterEmployeeId || u.EmployeeId == request.ActualUserEmployeeId)
            .Select(u => u.Id).ToListAsync(cancellationToken)).ToHashSet();

    /// <summary>The logins of the three managers. Empty when there is no manager, or the manager cannot sign in.</summary>
    private async Task<Managers> ManagersAsync(Employee employee, CancellationToken cancellationToken)
    {
        var department = await db.Set<Department>().Where(d => d.Id == employee.DepartmentId)
            .Select(d => d.ManagerEmployeeId).SingleAsync(cancellationToken);
        var branch = await db.Set<Branch>().Where(b => b.Id == employee.BranchId)
            .Select(b => b.ManagerEmployeeId).SingleAsync(cancellationToken);
        var logins = await db.Users.Where(u => u.EmployeeId != null
                && (u.EmployeeId == employee.ReportingManagerId || u.EmployeeId == department || u.EmployeeId == branch))
            .ToDictionaryAsync(u => u.EmployeeId!.Value, u => u.Id, cancellationToken);

        long? LoginOf(long? managerId) => managerId is { } id && logins.TryGetValue(id, out var user) ? user : null;
        return new Managers(LoginOf(employee.ReportingManagerId), LoginOf(department), LoginOf(branch));
    }

    private async Task<IReadOnlyList<long>> BackupsAsync(
        IReadOnlyList<Holder> holders, IReadOnlySet<long> own, CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var backups = await db.Set<ApproverBackup>()
            .Where(b => b.UserId == currentUser.UserId && b.EndedAt == null && b.ValidFrom <= today
                && (b.ValidTo == null || b.ValidTo >= today))
            .Select(b => b.BackupUserId).Distinct().ToListAsync(cancellationToken);
        return [.. backups.Where(id => !own.Contains(id) && holders.Any(h => h.UserId == id))];
    }

    private sealed record Holder(long UserId, long RoleId, long? BranchId, long? DepartmentId);

    private sealed record Managers(long? Reporting, long? Department, long? Branch);
}
