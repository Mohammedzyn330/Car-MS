using System.Data;
using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Approvals;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Approvals;

public sealed class WorkflowService(FemsDbContext db, IAccessService access, CompanyClock clock) : IWorkflowService
{
    private const decimal LargestAmount = 999_999_999.99m;

    public async Task<IReadOnlyList<WorkflowView>> ListAsync(CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        return await Current().OrderBy(w => w.Rules.Min(r => (int?)r.Priority)).ThenBy(w => w.Name)
            .Select(ToView()).ToListAsync(cancellationToken);
    }

    public async Task<WorkflowChoices> ChoicesAsync(CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        var (approverRoles, approvers) = (ApproverRoles(), Approvers());
        return new WorkflowChoices(
            await db.Roles.Where(r => r.IsActive).OrderBy(r => r.Name)
                .Select(r => new ApproverChoice(r.Id, r.Name, approverRoles.Contains(r.Id))).ToListAsync(cancellationToken),
            await db.Users.Where(u => u.IsActive).OrderBy(u => u.Email)
                .Select(u => new ApproverChoice(
                    u.Id, u.Employee == null ? u.Email : u.Employee.Name + " · " + u.Email, approvers.Contains(u.Id)))
                .ToListAsync(cancellationToken),
            await db.Set<Branch>().Where(b => b.IsActive).OrderBy(b => b.Name)
                .Select(b => new Reference(b.Id, b.Name)).ToListAsync(cancellationToken),
            await db.Set<Department>().Where(d => d.IsActive).OrderBy(d => d.Name)
                .Select(d => new Reference(d.Id, d.Name)).ToListAsync(cancellationToken),
            await db.Set<ExpenseCategory>().Where(c => c.IsActive).OrderBy(c => c.NameEn)
                .Select(c => new LookupReference(c.Id, c.NameEn, c.NameAr)).ToListAsync(cancellationToken));
    }

    public async Task<WorkflowView> CreateAsync(WorkflowInput input, CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        // Serializable, so two admins cannot take the same priority at the same moment.
        await using var transaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await CheckAsync(input, null, cancellationToken);
        var workflow = Build(input, null);
        db.Add(workflow);
        await db.SaveOrExplainAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await FindAsync(workflow.Id, cancellationToken);
    }

    public async Task<WorkflowView> ChangeAsync(long id, WorkflowInput input, CancellationToken cancellationToken)
    {
        await CheckAccessAsync(cancellationToken);
        await using var transaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var old = await db.Set<ApprovalWorkflow>().SingleOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundException();
        if (!old.IsCurrent || input.RowVersion is null || !input.RowVersion.SequenceEqual(old.RowVersion))
        {
            throw new RuleException(RuleCodes.ChangedBySomeoneElse);
        }

        await CheckAsync(input, id, cancellationToken);
        old.IsCurrent = false;
        await db.SaveOrExplainAsync(cancellationToken); // First, so the name is free for the new version.
        var workflow = Build(input, old);
        db.Add(workflow);
        await db.SaveOrExplainAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await FindAsync(workflow.Id, cancellationToken);
    }

    private ApprovalWorkflow Build(WorkflowInput input, ApprovalWorkflow? previous) => new()
    {
        Name = input.Name.Trim(),
        IsActive = input.IsActive,
        Version = (previous?.Version ?? 0) + 1,
        PreviousId = previous?.Id,
        ValidFrom = clock.Today,
        Rules =
        [
            .. input.Rules.Select(r => new ApprovalWorkflowRule
            {
                Priority = r.Priority, MinAmount = r.MinAmount, MaxAmount = r.MaxAmount, BranchId = r.BranchId,
                DepartmentId = r.DepartmentId, CategoryId = r.CategoryId, RequestType = r.RequestType,
            }),
        ],
        Steps =
        [
            .. input.Steps.Select((s, index) => new ApprovalWorkflowStep
            {
                StepOrder = index + 1,
                ApproverType = s.ApproverType,
                RoleId = s.ApproverType == ApproverType.Role ? s.RoleId : null,
                UserId = s.ApproverType == ApproverType.SpecificUser ? s.UserId : null,
                ScopeRule = s.ApproverType == ApproverType.Role ? s.ScopeRule : ApproverScope.Any,
                MinAmount = s.MinAmount,
            }),
        ],
    };

    private async Task CheckAsync(WorkflowInput input, long? replaced, CancellationToken cancellationToken)
    {
        if (input.Rules.Count == 0) throw new RuleException(RuleCodes.RuleNeeded);
        // Without such a step a small amount would have nobody to approve it.
        if (input.Steps.All(s => s.MinAmount is not null)) throw new RuleException(RuleCodes.StepForEveryAmount);
        if (input.Rules.SelectMany(r => new[] { r.MinAmount, r.MaxAmount }).Concat(input.Steps.Select(s => s.MinAmount))
                .Any(a => a is { } amount
                    && (amount < 0 || amount > LargestAmount || decimal.Round(amount, 2) != amount))
            || input.Rules.Any(r => r.MaxAmount <= (r.MinAmount ?? 0)))
        {
            throw new RuleException(RuleCodes.AmountRangeWrong);
        }

        foreach (var step in input.Steps)
        {
            var found = step.ApproverType switch
            {
                ApproverType.Role =>
                    await db.Roles.AnyAsync(r => r.Id == step.RoleId && r.IsActive, cancellationToken),
                ApproverType.SpecificUser =>
                    await db.Users.AnyAsync(u => u.Id == step.UserId && u.IsActive, cancellationToken),
                _ => true,
            };
            if (!found) throw new RuleException(RuleCodes.ApproverMissing);

            // Otherwise the request would wait for someone who is not allowed to approve it, such as the accountant
            // (decision Q11). A manager is only known when a request is sent, so that is checked then.
            var canApprove = step.ApproverType switch
            {
                ApproverType.Role => await ApproverRoles().ContainsAsync(step.RoleId!.Value, cancellationToken),
                ApproverType.SpecificUser => await Approvers().ContainsAsync(step.UserId!.Value, cancellationToken),
                _ => true,
            };
            if (!canApprove) throw new RuleException(RuleCodes.ApproverCannotApprove);
        }

        foreach (var rule in input.Rules)
        {
            if ((rule.BranchId is { } branch
                    && !await db.Set<Branch>().AnyAsync(b => b.Id == branch, cancellationToken))
                || (rule.DepartmentId is { } department
                    && !await db.Set<Department>().AnyAsync(d => d.Id == department, cancellationToken))
                || (rule.CategoryId is { } category
                    && !await db.Set<ExpenseCategory>().AnyAsync(c => c.Id == category, cancellationToken)))
            {
                throw new RuleException(RuleCodes.UnknownReference);
            }
        }

        if (!input.IsActive) return;

        // Each priority once among the workflows in use, so it is always clear which one applies.
        var priorities = input.Rules.Select(r => r.Priority).ToList();
        if (priorities.Distinct().Count() != priorities.Count
            || await Current().Where(w => w.IsActive && w.Id != replaced)
                .SelectMany(w => w.Rules).AnyAsync(r => priorities.Contains(r.Priority), cancellationToken))
        {
            throw new RuleException(RuleCodes.PriorityTaken);
        }
    }

    private IQueryable<long> ApproverRoles() => db.Roles
        .Where(r => r.IsActive && r.Permissions.Any(p => p.PermissionKey == PermissionKeys.ExpenseApprove))
        .Select(r => r.Id);

    /// <summary>The users who have such a role today.</summary>
    private IQueryable<long> Approvers()
    {
        var (today, roles) = (clock.Today, ApproverRoles());
        return db.UserRoleAssignments
            .Where(a => roles.Contains(a.RoleId) && a.EndedAt == null && a.ValidFrom <= today
                && (a.ValidTo == null || a.ValidTo >= today))
            .Select(a => a.UserId);
    }

    private IQueryable<ApprovalWorkflow> Current() => db.Set<ApprovalWorkflow>().Where(w => w.IsCurrent);

    private Task<WorkflowView> FindAsync(long id, CancellationToken cancellationToken) =>
        db.Set<ApprovalWorkflow>().Where(w => w.Id == id).Select(ToView()).SingleAsync(cancellationToken);

    private static Expression<Func<ApprovalWorkflow, WorkflowView>> ToView() => w => new WorkflowView(
        w.Id, w.Name, w.IsActive, w.Version, w.ValidFrom,
        w.Rules.OrderBy(r => r.Priority).Select(r => new WorkflowRuleData(
            r.Priority, r.MinAmount, r.MaxAmount, r.BranchId, r.DepartmentId, r.CategoryId, r.RequestType)).ToList(),
        w.Steps.OrderBy(s => s.StepOrder).Select(s => new WorkflowStepData(
            s.ApproverType, s.RoleId, s.UserId, s.ScopeRule, s.MinAmount)).ToList(),
        w.RowVersion);

    private async Task CheckAccessAsync(CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.AdminWorkflowsManage], cancellationToken);
        if (scope is not { All: true }) throw new AccessDeniedException();
    }
}

public static class ApprovalsExtensions
{
    public static IServiceCollection AddFemsApprovals(this IServiceCollection services) =>
        services.AddScoped<IWorkflowService, WorkflowService>().AddScoped<ApprovalRouter>()
            .AddScoped<IApprovalService, ApprovalService>();
}
