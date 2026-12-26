using Fems.Application.Access;
using Fems.Application.Approvals;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Application.Files;
using Fems.Application.Organization;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Common;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Expenses;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Approvals;

public sealed class ApprovalService(
    FemsDbContext db, ICurrentUser currentUser, IAccessService access, CompanyClock clock, IFileStore files)
    : IApprovalService
{
    private const int PageSize = 20;

    private static readonly ApprovalAction[] ApproverActions =
        [.. Enum.GetValues<ApproverDecision>().Select(d => (ApprovalAction)d)];

    private static readonly RequestStatus[] Waiting =
        [.. Enum.GetValues<RequestStatus>().Where(s => s.WaitsForApproval())];

    public async Task<IReadOnlyList<ApprovalItem>> WaitingAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId!.Value;
        var standsInFor = await StandsInForAsync(cancellationToken);
        var ids = await (
            from request in db.Set<ExpenseRequest>()
            join route in await RoutesInReachAsync(cancellationToken)
                on new { request.Id, Version = request.CurrentVersion }
                equals new { Id = route.RequestId, Version = route.RequestVersionNo }
            where Waiting.Contains(request.RequestStatus) && route.Steps.Any(s => s.State == ApprovalStepState.Active
                && s.Approvers.Any(a => a.UserId == userId || standsInFor.Contains(a.UserId)))
            orderby request.SubmittedAt, request.Id
            select request.Id).ToListAsync(cancellationToken);
        return await ToItemsAsync(ids, cancellationToken);
    }

    public async Task<PagedResult<ApprovalItem>> DecidedAsync(int page, CancellationToken cancellationToken)
    {
        var routes = await RoutesInReachAsync(cancellationToken);
        var mine = MyDecisions().GroupBy(h => h.RequestId).Select(g => new { Id = g.Key, Last = g.Max(h => h.Id) })
            .Where(m => routes.Any(r => r.RequestId == m.Id));
        var total = await mine.CountAsync(cancellationToken);
        var shown = await mine.OrderByDescending(m => m.Last).Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync(cancellationToken);
        var last = shown.Select(m => m.Last).ToList();
        var actions = await db.Set<ApprovalHistory>().Where(h => last.Contains(h.Id))
            .ToDictionaryAsync(h => h.RequestId, h => new { h.Action, h.CreatedAt }, cancellationToken);
        var items = await ToItemsAsync([.. shown.Select(m => m.Id)], cancellationToken);
        return new PagedResult<ApprovalItem>(
            [
                .. items.Select(i => i with
                {
                    MyAction = actions[i.RequestId].Action, MyActionAt = actions[i.RequestId].CreatedAt,
                }),
            ], total);
    }

    public async Task<FileDownload> OpenAttachmentAsync(
        long requestId, long attachmentId, CancellationToken cancellationToken)
    {
        var (request, _, _) = await FindAsync(requestId, cancellationToken);
        var attachment = await (await SentAttachmentsAsync(request, cancellationToken))
            .SingleOrDefaultAsync(a => a.Id == attachmentId, cancellationToken) ?? throw new NotFoundException();
        return await files.OpenAndLogAsync(attachment.FileId, attachment, request.RequestNo, cancellationToken);
    }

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
    /// steps or the backup of one, or someone who decided about it before; who may still approve for this branch or department, and whose own request it is not.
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

        var standsInFor = (await StandsInForAsync(cancellationToken)).ToHashSet();
        var scope = await access.FindScopeAsync([PermissionKeys.ExpenseApprove], cancellationToken);
        var isOwn = request.CreatedBy == userId || await db.Users.AnyAsync(u => u.Id == userId
            && (u.EmployeeId == request.RequesterEmployeeId || u.EmployeeId == request.ActualUserEmployeeId),
            cancellationToken);
        return !isOwn && Covers(scope, route) && (route.Steps.Any(s => MayDecide(s, standsInFor))
                || await MyDecisions().AnyAsync(h => h.RequestId == requestId, cancellationToken))
            ? (request, route, standsInFor)
            : throw new NotFoundException();
    }

    private async Task<List<long>> StandsInForAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        return await db.Set<ApproverBackup>()
            .Where(b => b.BackupUserId == currentUser.UserId && b.EndedAt == null && b.ValidFrom <= today
                && (b.ValidTo == null || b.ValidTo >= today))
            .Select(b => b.UserId).ToListAsync(cancellationToken);
    }

    private IQueryable<ApprovalHistory> MyDecisions() => db.Set<ApprovalHistory>()
        .Where(h => h.ActorUserId == currentUser.UserId && ApproverActions.Contains(h.Action));

    /// <summary>
    /// The routes of what the user may see as an approver, by the same rules as <see cref="FindAsync"/>: the newest
    /// version, in a place where they may approve, and not of their own requests.
    /// </summary>
    private async Task<IQueryable<ApprovalRouteSnapshot>> RoutesInReachAsync(CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.ExpenseApprove], cancellationToken)
            ?? throw new AccessDeniedException();
        var userId = currentUser.UserId!.Value;
        var employeeId = await db.Users.Where(u => u.Id == userId).Select(u => u.EmployeeId)
            .SingleAsync(cancellationToken);
        return db.Set<ApprovalRouteSnapshot>().Where(route =>
            (scope.All || scope.BranchIds.Contains(route.BranchId) || scope.DepartmentIds.Contains(route.DepartmentId))
            && db.Set<ExpenseRequest>().Any(r => r.Id == route.RequestId && r.CurrentVersion == route.RequestVersionNo
                && r.DeletedAt == null && r.CreatedBy != userId && r.RequesterEmployeeId != employeeId
                && r.ActualUserEmployeeId != employeeId));
    }

    /// <summary>In the order of the ids.</summary>
    private async Task<List<ApprovalItem>> ToItemsAsync(List<long> ids, CancellationToken cancellationToken)
    {
        var requests = await (
            from r in db.Set<ExpenseRequest>().AsNoTracking()
            join v in db.Set<ExpenseRequestVersion>() on new { r.Id, No = r.CurrentVersion }
                equals new { Id = v.RequestId, No = v.VersionNo }
            where ids.Contains(r.Id)
            select new
            {
                Request = r, Version = v, Requester = r.RequesterEmployee!.Name,
                Last = db.Set<ApprovalHistory>()
                    .Where(h => h.RequestId == r.Id && h.Action != ApprovalAction.DecideFine)
                    .OrderByDescending(h => h.Id).Select(h => (ApprovalAction?)h.Action).FirstOrDefault(),
            }).ToDictionaryAsync(x => x.Request.Id, cancellationToken);
        return
        [
            .. ids.Select(id => requests[id]).Select(x =>
            {
                var sent = SentContent.Read(x.Version);
                return new ApprovalItem(
                    x.Request.Id, x.Request.RequestNo, x.Request.RequestStatus, x.Request.RequestType, x.Requester,
                    sent.VehiclePlate, sent.Category, sent.TotalAmount, sent.SubmittedAt, sent.DuplicateSuspected,
                    sent.IsInvoiceException, x.Request.FineLiability,
                    x.Request.RequestStatus.WaitsForApproval() && x.Last == ApprovalAction.RequestInformation,
                    null, null);
            }),
        ];
    }

    /// <summary>
    /// The files as they were sent, with those of an answer. While the employee corrects the request, what they change
    /// is not shown yet.
    /// </summary>
    private async Task<IQueryable<ExpenseAttachment>> SentAttachmentsAsync(
        ExpenseRequest request, CancellationToken cancellationToken)
    {
        var all = db.Set<ExpenseAttachment>().Where(a => a.RequestId == request.Id);
        if (request.RequestStatus != RequestStatus.CorrectionRequired) return all.Where(a => a.RemovedAt == null);

        var sentBack = await db.Set<ApprovalHistory>()
            .Where(h => h.RequestId == request.Id && h.Action == ApprovalAction.RequestCorrection)
            .MaxAsync(h => h.CreatedAt, cancellationToken);
        return all.Where(a => a.CreatedAt <= sentBack && (a.RemovedAt == null || a.RemovedAt > sentBack));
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
        var versions = await db.Set<ExpenseRequestVersion>().AsNoTracking().Where(v => v.RequestId == request.Id)
            .OrderByDescending(v => v.VersionNo).ToListAsync(cancellationToken);
        var sent = SentContent.Read(versions[0]);
        var model = await db.Set<Vehicle>().Where(v => v.Id == sent.VehicleId).Select(v => v.Brand + " " + v.Model)
            .SingleAsync(cancellationToken);
        var attachments = await (await SentAttachmentsAsync(request, cancellationToken)).OrderBy(a => a.Id)
            .Select(a => new SentAttachment(
                a.Id, a.Kind, a.File!.OriginalName, a.File.ContentType.StartsWith("image/")))
            .ToListAsync(cancellationToken);
        var same = sent.DuplicateSuspected
            ? await db.FindSameReceiptAsync(request.Id, sent.Receipt, cancellationToken)
            : [];
        var sameReceipts = await db.Set<ExpenseRequest>().Where(r => same.Contains(r.Id)).OrderBy(r => r.Id)
            .Select(r => new SameReceipt(r.RequestNo, r.RequestStatus, r.ExpenseDate, r.TotalAmount))
            .ToListAsync(cancellationToken);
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
            sent.IsInvoiceException, sent.InvoiceExceptionReason, request.FineLiability,
            new SentRequest(
                request.RequestType, new Reference(sent.VehicleId, $"{sent.VehiclePlate} · {model}"), sent.Category,
                sent.ExpenseDate, sent.TotalAmount, sent.HasVat, sent.VatRate, sent.TaxableAmount, sent.VatAmount,
                sent.Odometer, sent.SupplierName, sent.InvoiceNumber, sent.InvoiceDate, sent.Remarks, sent.SubmittedAt),
            attachments, sent.DuplicateSuspected, sameReceipts,
            [.. versions.Skip(1).Select(SentContent.ToEarlier)]);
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
