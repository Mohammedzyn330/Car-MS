using Fems.Domain.Approvals;
using Fems.Domain.Expenses;

namespace Fems.UnitTests;

public sealed class ApprovalRoutingTests
{
    private const long Manager = 1, Finance = 2, General = 3, Executive = 4, Backup = 9;
    private static readonly RoutedRequest Request =
        new(500m, ExpenseRequestType.Reimbursement, BranchId: 10, DepartmentId: 20, CategoryId: 31, CategoryGroupId: 30);

    [Theory] // The thresholds of BRD 7.1.
    [InlineData("0.01", new[] { Manager })]
    [InlineData("500", new[] { Manager })]
    [InlineData("500.01", new[] { Manager, Finance })]
    [InlineData("2000", new[] { Manager, Finance })]
    [InlineData("2000.01", new[] { Manager, Finance, General })]
    [InlineData("5000", new[] { Manager, Finance, General })]
    [InlineData("5000.01", new[] { Manager, Finance, General, Executive })]
    public void Amount_DecidesWhichStepsAreAsked(string amount, long[] approvers)
    {
        var plan = Plan(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture))!;

        plan.Select(s => s.Approvers.Single()).Should().Equal(approvers);
        plan[0].State.Should().Be(ApprovalStepState.Active);
        plan.Skip(1).Should().NotContain(s => s.State != ApprovalStepState.Waiting);
    }

    [Theory] // Decision Q14.
    [InlineData(Manager, 100, new[] { Finance })] // The next level, although the amount alone does not need it.
    [InlineData(Manager, 1000, new[] { Finance })]
    [InlineData(Finance, 1000, new[] { Manager, General })]
    [InlineData(Finance, 3000, new[] { Manager, General })]
    [InlineData(Executive, 9000, new[] { Manager, Finance, General, Backup })]
    public void OwnRequestOfAnApprover_GoesToTheNextLevelUp(long requester, int amount, long[] approvers)
    {
        var plan = Plan(amount, requester)!;

        plan.SelectMany(s => s.Approvers).Should().Equal(approvers);
        plan.Should().ContainSingle(s => s.State == ApprovalStepState.Skipped);
        plan.Should().ContainSingle(s => s.State == ApprovalStepState.Active)
            .Which.Approvers.Should().Equal(approvers[0]);
        plan.Any(s => s.ByBackup).Should().Be(requester == Executive);
    }

    [Fact]
    public void OwnRequest_ThatCoversTwoLevels_SkipsBoth()
    {
        var steps = Steps(Finance).Select(s => s.Step.StepOrder == 3 ? s with { IsOwn = true } : s);

        ApprovalRouting.Plan(steps, 1000m, [])!.SelectMany(s => s.Approvers).Should().Equal(Manager, Executive);
    }

    [Fact]
    public void Plan_IsRefused_WhenAStepHasNobody()
    {
        Plan(9000, Executive, backups: []).Should().BeNull();
        ApprovalRouting.Plan(Steps().Select(s => s.Step.StepOrder == 2 ? s with { Approvers = [] } : s), 501m, [])
            .Should().BeNull();
        // A step that is not asked may be empty.
        ApprovalRouting.Plan(Steps().Select(s => s.Step.StepOrder == 2 ? s with { Approvers = [] } : s), 500m, [])
            .Should().NotBeNull();
        ApprovalRouting.Plan([], 500m, [Backup]).Should().BeNull();
    }

    [Fact]
    public void Rule_FitsWhenEveryConditionFits_AndTheLowestPriorityWins()
    {
        var any = new ApprovalWorkflowRule { Priority = 100 };
        ApprovalWorkflowRule[] fitting =
        [
            new() { Priority = 1, MinAmount = 499.99m }, new() { Priority = 1, MaxAmount = 500m },
            new() { Priority = 1, BranchId = 10 }, new() { Priority = 1, DepartmentId = 20 },
            new() { Priority = 1, CategoryId = 31 }, new() { Priority = 1, CategoryId = 30 }, // Its group.
            new() { Priority = 1, RequestType = ExpenseRequestType.Reimbursement },
        ];
        ApprovalWorkflowRule[] other =
        [
            new() { Priority = 1, MinAmount = 500m }, new() { Priority = 1, MaxAmount = 499.99m },
            new() { Priority = 1, BranchId = 11 }, new() { Priority = 1, DepartmentId = 21 },
            new() { Priority = 1, CategoryId = 32 }, new() { Priority = 1, RequestType = ExpenseRequestType.Advance },
            new() { Priority = 1, BranchId = 10, CategoryId = 32 },
        ];

        fitting.Should().OnlyContain(r => ApprovalRouting.Choose(new[] { any, r }, Request) == r);
        other.Should().OnlyContain(r => ApprovalRouting.Choose(new[] { r, any }, Request) == any);
        ApprovalRouting.Choose(other, Request).Should().BeNull();
        ApprovalRouting.Choose([new() { Priority = 1, CategoryId = 30 }], Request with { CategoryGroupId = null })
            .Should().BeNull();
    }

    [Fact]
    public void Require_KeepsAStepOnlyForThoseWhoMayDecide()
    {
        List<ApprovalStep> steps = [Sent(1, ApprovalStepState.Active, 1), Sent(2, ApprovalStepState.Waiting, 2, 3)];

        ApprovalRouting.Require(steps, [3, 9]).Should().BeSameAs(steps[1]);

        steps.Should().HaveCount(2);
        steps[1].Approvers.Select(a => a.UserId).Should().Equal(3);
    }

    [Fact]
    public void Require_AddsAStepAtTheEnd_WhenNoneIsLeftForThem()
    {
        // User 3 approved already, but not this.
        List<ApprovalStep> steps = [Sent(1, ApprovalStepState.Approved, 3), Sent(2, ApprovalStepState.Active, 1)];

        var added = ApprovalRouting.Require(steps, [3])!;

        steps.Should().HaveCount(3).And.EndWith(added);
        (added.StepOrder, added.State, added.WorkflowStepId).Should().Be((3, ApprovalStepState.Waiting, null));
        ApprovalRouting.Require(steps, []).Should().BeNull();
    }

    private static ApprovalStep Sent(int order, ApprovalStepState state, params long[] approvers) => new()
    {
        StepOrder = order, WorkflowStepId = order, State = state, ByBackup = false,
        Approvers = [.. approvers.Select(id => new ApprovalStepApprover { UserId = id })],
    };

    private static IReadOnlyList<PlannedStep>? Plan(decimal amount, long requester = 0, long[]? backups = null) =>
        ApprovalRouting.Plan(Steps(requester), amount, backups ?? [Backup]);

    private static IEnumerable<StepApprovers> Steps(long requester = 0) =>
        new (long User, decimal? Above)[] { (Manager, null), (Finance, 500), (General, 2000), (Executive, 5000) }
            .Select((s, index) => new StepApprovers(
                new ApprovalWorkflowStep { StepOrder = index + 1, MinAmount = s.Above }, s.User == requester, [s.User]));
}
