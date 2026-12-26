using Fems.Application.Access;
using Fems.Application.Approvals;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Common;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Approvals;

public sealed class ApprovalService(
    FemsDbContext db, ICurrentUser currentUser, IAccessService access, CompanyClock clock) : IApprovalService
{
    public async Task<ApprovalView> GetAsync(long requestId, CancellationToken cancellationToken)
    {
        var (request, route, standsInFor) = await FindAsync(requestId, cancellationToken);
        return await ToViewAsync(request, route, standsInFor, cancellationToken);
    }

    public async Task<ApprovalView> DecideAsync(
        long requestId, DecisionInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // Until the end of the transaction, so two approvers of one step decide one after the other.
        await db.Database.ExecuteSqlAsync(
            $"SELECT Id FROM ExpenseRequests WITH (UPDLOCK, HOLDLOCK) WHERE Id = {requestId}", cancellationToken);
        var (request, route, standsInFor) = await FindAsync(requestId, cancellationToken);

        var step = ActiveStep(request, route);
        if (step is null || step.Id != input.StepId || !MayDecide(step, standsInFor))
        {
            throw new RuleException(RuleCodes.NotWaitingForYou);
        }

        var action = (ApprovalAction)input.Action!.Value;
        var remarks = Text.Clean(input.Remarks);
        if (action != ApprovalAction.Approve && remarks is null)
        {
            throw new RuleException(RuleCodes.ReasonNeeded, "remarks");
        }

        await CheckPermissionsAsync(action, step, route, cancellationToken);
        if (action == ApprovalAction.DecideFine) request.FineLiability = FineOf(step, input);
        if (action == ApprovalAction.Approve && step.IsFineDecision) CheckFinePaidByCompany(request);

        var from = request.RequestStatus;
        request.RequestStatus = Apply(action, step, route, from);
        db.Add(new ApprovalHistory
        {
            RequestId = request.Id,
            StepId = step.Id,
            StepOrder = step.StepOrder,
            ActorUserId = currentUser.UserId!.Value,
            OnBehalfOfUserId = IsApprover(step, currentUser.UserId.Value)
                ? null
                : step.Approvers.Select(a => a.UserId).First(standsInFor.Contains),
            Action = action,
            FromStatus = from,
            ToStatus = request.RequestStatus,
            Remarks = remarks,
            FineLiability = action == ApprovalAction.DecideFine ? request.FineLiability : null,
        });
        await db.SaveOrExplainAsync(cancellationToken);
        var view = await ToViewAsync(request, route, standsInFor, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    /// <summary>
    /// An approver may be on the step for another reason, stand in for someone, or have lost the permission since.
    /// </summary>
    private async Task CheckPermissionsAsync(
        ApprovalAction action, ApprovalStep step, ApprovalRouteSnapshot route, CancellationToken cancellationToken)
    {
        if (action == ApprovalAction.Approve && step.IsInvoiceException)
        {
            await CheckAsync(PermissionKeys.ExpenseApproveExceptionInvoice);
        }

        if (action == ApprovalAction.DecideFine || (action == ApprovalAction.Approve && step.IsFineDecision))
        {
            await CheckAsync(PermissionKeys.FinanceFineDecide);
        }

        async Task CheckAsync(string permission)
        {
            if (!Covers(await access.FindScopeAsync([permission], cancellationToken), route))
            {
                throw new RuleException(RuleCodes.PermissionNeeded);
            }
        }
    }

    private static bool Covers(DataScope? scope, ApprovalRouteSnapshot route) =>
        scope is not null && (scope.All || scope.BranchIds.Contains(route.BranchId)
            || scope.DepartmentIds.Contains(route.DepartmentId));

    private static FineLiability FineOf(ApprovalStep step, DecisionInput input)
    {
        if (!step.IsFineDecision) throw new RuleException(RuleCodes.NotAFine);
        return input.FineLiability is { } liability and not FineLiability.Undecided
            ? liability
            : throw new RuleException(RuleCodes.FineUndecided, "fineLiability");
    }

    /// <summary>What happens to the money when the employee is liable is not decided yet, so nothing is approved.</summary>
    private static void CheckFinePaidByCompany(ExpenseRequest request)
    {
        if (request.FineLiability == FineLiability.EmployeeLiability) throw new RuleException(RuleCodes.FineOfEmployee);
        if (request.FineLiability != FineLiability.CompanyCost) throw new RuleException(RuleCodes.FineUndecided);
    }

    /// <summary>Moves the route on and returns the new status of the request.</summary>
    private static RequestStatus Apply(
        ApprovalAction action, ApprovalStep step, ApprovalRouteSnapshot route, RequestStatus status)
    {
        switch (action)
        {
            case ApprovalAction.Approve:
                step.State = ApprovalStepState.Approved;
                var next = route.Steps.Where(s => s.State == ApprovalStepState.Waiting).MinBy(s => s.StepOrder);
                if (next is null) return RequestStatus.Approved;
                next.State = ApprovalStepState.Active;
                return RequestStatus.PendingApproval;
            case ApprovalAction.Reject:
                step.State = ApprovalStepState.Rejected;
                return RequestStatus.Rejected;
            case ApprovalAction.RequestCorrection:
                return RequestStatus.CorrectionRequired; // The step stays active: approval may go on here (Q19).
            case ApprovalAction.RequestInformation or ApprovalAction.DecideFine:
                return status;
            default:
                throw new InvalidOperationException($"Unknown action {action}.");
        }
    }

    /// <summary>
    /// The request with the route of its newest version, if the user has a part in it: an approver of one of the
    /// steps or the backup of one, who may still approve for this branch or department, and whose own request it is not.
    /// </summary>
    private async Task<(ExpenseRequest Request, ApprovalRouteSnapshot Route, IReadOnlySet<long> StandsInFor)> FindAsync(
        long requestId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var request = await db.Set<ExpenseRequest>()
            .SingleOrDefaultAsync(r => r.Id == requestId && r.DeletedAt == null, cancellationToken)
            ?? throw new NotFoundException();
        var route = await db.Set<ApprovalRouteSnapshot>().Include(r => r.Steps).ThenInclude(s => s.Approvers)
            .SingleOrDefaultAsync(
                r => r.RequestId == requestId && r.RequestVersionNo == request.CurrentVersion, cancellationToken)
            ?? throw new NotFoundException();

        var today = clock.Today;
        var standsInFor = (await db.Set<ApproverBackup>()
            .Where(b => b.BackupUserId == userId && b.EndedAt == null && b.ValidFrom <= today
                && (b.ValidTo == null || b.ValidTo >= today))
            .Select(b => b.UserId).ToListAsync(cancellationToken)).ToHashSet();
        var scope = await access.FindScopeAsync([PermissionKeys.ExpenseApprove], cancellationToken);
        var isOwn = request.CreatedBy == userId || await db.Users.AnyAsync(u => u.Id == userId
            && (u.EmployeeId == request.RequesterEmployeeId || u.EmployeeId == request.ActualUserEmployeeId),
            cancellationToken);
        return !isOwn && Covers(scope, route) && route.Steps.Any(s => MayDecide(s, standsInFor))
            ? (request, route, standsInFor)
            : throw new NotFoundException();
    }

    private static ApprovalStep? ActiveStep(ExpenseRequest request, ApprovalRouteSnapshot route) =>
        request.RequestStatus.WaitsForApproval()
            ? route.Steps.SingleOrDefault(s => s.State == ApprovalStepState.Active)
            : null;

    private bool MayDecide(ApprovalStep step, IReadOnlySet<long> standsInFor) =>
        IsApprover(step, currentUser.UserId!.Value) || step.Approvers.Any(a => standsInFor.Contains(a.UserId));

    private static bool IsApprover(ApprovalStep step, long userId) => step.Approvers.Any(a => a.UserId == userId);

    private async Task<ApprovalView> ToViewAsync(
        ExpenseRequest request, ApprovalRouteSnapshot route, IReadOnlySet<long> standsInFor,
        CancellationToken cancellationToken)
    {
        var ids = route.Steps.SelectMany(s => s.Approvers).Select(a => a.UserId).ToHashSet();
        var names = await db.Users.Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, Name = u.Employee == null ? u.Email : u.Employee.Name })
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);
        var requester = await db.Set<Employee>().Where(e => e.Id == request.RequesterEmployeeId)
            .Select(e => e.Name).SingleAsync(cancellationToken);
        var active = ActiveStep(request, route);
        return new ApprovalView(
            request.Id, request.RequestNo, request.RequestStatus, requester,
            active is not null && MayDecide(active, standsInFor) ? active.Id : null,
            [
                .. route.Steps.OrderBy(s => s.StepOrder).Select(s => new ApprovalStepView(
                    s.StepOrder, s.State, s.ByBackup, [.. s.Approvers.Select(a => names[a.UserId]).Order()],
                    s.IsInvoiceException, s.IsFineDecision)),
            ],
            await db.DecisionsOf(request.Id).ToListAsync(cancellationToken),
            request.IsInvoiceException, request.InvoiceExceptionReason, request.FineLiability);
    }
}

internal static class ApprovalQueries
{
    /// <summary>What was decided about a request, oldest first, over all its versions.</summary>
    public static IQueryable<DecisionView> DecisionsOf(this FemsDbContext db, long requestId) =>
        from h in db.Set<ApprovalHistory>()
        join actor in db.Users on h.ActorUserId equals actor.Id
        from approver in db.Users.Where(u => u.Id == h.OnBehalfOfUserId).DefaultIfEmpty()
        where h.RequestId == requestId
        orderby h.Id
        select new DecisionView(
            h.Action, h.StepOrder, actor.Employee == null ? actor.Email : actor.Employee.Name,
            approver == null ? null : approver.Employee == null ? approver.Email : approver.Employee.Name,
            h.Remarks, h.CreatedAt, h.FineLiability);
}
