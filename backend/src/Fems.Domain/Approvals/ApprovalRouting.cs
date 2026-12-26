using Fems.Domain.Expenses;

namespace Fems.Domain.Approvals;

/// <summary>What the conditions of a route look at. The branch and department are those of the employee.</summary>
/// <param name="CategoryGroupId">The group of the category, if it is in one.</param>
public sealed record RoutedRequest(
    decimal Amount, ExpenseRequestType Type, long BranchId, long DepartmentId, long CategoryId, long? CategoryGroupId);

/// <param name="IsOwn">The person who asks for the money is an approver of this step.</param>
/// <param name="Approvers">Users who may approve this request at this step.</param>
public sealed record StepApprovers(ApprovalWorkflowStep Step, bool IsOwn, IReadOnlyList<long> Approvers);

/// <param name="Approvers">Nobody when the step is skipped.</param>
public sealed record PlannedStep(
    ApprovalWorkflowStep Step, ApprovalStepState State, IReadOnlyList<long> Approvers, bool ByBackup = false);

/// <summary>Works out who has to approve a request (BRD 7.1).</summary>
public static class ApprovalRouting
{
    /// <summary>The fitting rule with the lowest priority number, or null when no route is for this request.</summary>
    public static ApprovalWorkflowRule? Choose(IEnumerable<ApprovalWorkflowRule> rules, RoutedRequest request) =>
        rules.Where(r => Fits(r, request)).MinBy(r => r.Priority);

    /// <summary>
    /// The steps for this amount, in order, or null when a step has nobody to approve it. An approver's own request
    /// goes to the next level up, even if the amount alone would not need that level. Above the top level there is
    /// only the backup of the requester (decision Q14).
    /// </summary>
    public static IReadOnlyList<PlannedStep>? Plan(
        IEnumerable<StepApprovers> steps, decimal amount, IReadOnlyList<long> backups)
    {
        var planned = new List<PlannedStep>();
        ApprovalWorkflowStep? passedUp = null;
        foreach (var (step, isOwn, approvers) in steps.OrderBy(s => s.Step.StepOrder))
        {
            if (step.MinAmount is { } above && amount <= above && passedUp is null) continue;

            if (isOwn)
            {
                planned.Add(new PlannedStep(step, ApprovalStepState.Skipped, []));
                passedUp = step;
                continue;
            }

            if (approvers.Count == 0) return null;
            planned.Add(new PlannedStep(step, ApprovalStepState.Waiting, approvers));
            passedUp = null;
        }

        if (passedUp is not null)
        {
            if (backups.Count == 0) return null;
            planned.Add(new PlannedStep(passedUp, ApprovalStepState.Waiting, backups, ByBackup: true));
        }

        var first = planned.FindIndex(s => s.State == ApprovalStepState.Waiting);
        if (first < 0) return null;
        planned[first] = planned[first] with { State = ApprovalStepState.Active };
        return planned;
    }

    /// <summary>
    /// Makes sure that one of these users has to decide, whatever route the admin built. A step that waits for one of
    /// them is then only for them; without such a step, one is added at the end. Null when there is nobody.
    /// </summary>
    public static ApprovalStep? Require(ICollection<ApprovalStep> steps, IReadOnlyCollection<long> allowed)
    {
        if (allowed.Count == 0) return null;
        var step = steps.Where(s => s.State is ApprovalStepState.Active or ApprovalStepState.Waiting)
            .OrderBy(s => s.StepOrder).FirstOrDefault(s => s.Approvers.Any(a => allowed.Contains(a.UserId)));
        if (step is null)
        {
            step = new ApprovalStep
            {
                StepOrder = steps.Max(s => s.StepOrder) + 1,
                WorkflowStepId = null,
                State = ApprovalStepState.Waiting,
                ByBackup = false,
                Approvers = [.. allowed.Select(id => new ApprovalStepApprover { UserId = id })],
            };
            steps.Add(step);
            return step;
        }

        foreach (var other in step.Approvers.Where(a => !allowed.Contains(a.UserId)).ToList())
        {
            step.Approvers.Remove(other);
        }

        return step;
    }

    /// <summary>Above the lower amount, up to and including the higher one. An empty condition fits everything.</summary>
    private static bool Fits(ApprovalWorkflowRule rule, RoutedRequest request) =>
        !(request.Amount <= rule.MinAmount) && !(request.Amount > rule.MaxAmount)
        && (rule.RequestType is null || rule.RequestType == request.Type)
        && (rule.BranchId is null || rule.BranchId == request.BranchId)
        && (rule.DepartmentId is null || rule.DepartmentId == request.DepartmentId)
        && (rule.CategoryId is null || rule.CategoryId == request.CategoryId
            || rule.CategoryId == request.CategoryGroupId);
}
