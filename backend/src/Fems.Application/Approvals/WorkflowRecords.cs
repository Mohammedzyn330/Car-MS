using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;

namespace Fems.Application.Approvals;

public sealed record WorkflowRuleData(
    [Range(1, 9999)] int Priority,
    decimal? MinAmount,
    decimal? MaxAmount,
    long? BranchId,
    long? DepartmentId,
    long? CategoryId,
    [EnumDataType(typeof(ExpenseRequestType))] ExpenseRequestType? RequestType);

/// <summary>The order of the list is the order of approval.</summary>
public sealed record WorkflowStepData(
    [EnumDataType(typeof(ApproverType))] ApproverType ApproverType,
    long? RoleId,
    long? UserId,
    [EnumDataType(typeof(ApproverScope))] ApproverScope ScopeRule,
    decimal? MinAmount);

public sealed record WorkflowInput(
    [Required, MaxLength(100)] string Name,
    bool IsActive,
    [Required, MaxLength(20)] IReadOnlyList<WorkflowRuleData> Rules,
    [Required, MaxLength(10)] IReadOnlyList<WorkflowStepData> Steps,
    byte[]? RowVersion);

public sealed record WorkflowView(
    long Id, string Name, bool IsActive, int Version, DateOnly ValidFrom,
    IReadOnlyList<WorkflowRuleData> Rules, IReadOnlyList<WorkflowStepData> Steps, byte[] RowVersion);

/// <param name="CanApprove">False for one that a saved route may still name, but a new one may not.</param>
public sealed record ApproverChoice(long Id, string Name, bool CanApprove);

public sealed record WorkflowChoices(
    IReadOnlyList<ApproverChoice> Roles, IReadOnlyList<ApproverChoice> Users, IReadOnlyList<Reference> Branches,
    IReadOnlyList<Reference> Departments, IReadOnlyList<LookupReference> Categories);

/// <summary>Workflows hold for the whole company, so they need an admin with the scope All.</summary>
public interface IWorkflowService
{
    Task<IReadOnlyList<WorkflowView>> ListAsync(CancellationToken cancellationToken);

    Task<WorkflowChoices> ChoicesAsync(CancellationToken cancellationToken);

    Task<WorkflowView> CreateAsync(WorkflowInput input, CancellationToken cancellationToken);

    /// <summary>Saves a new version and returns it; it has a new id.</summary>
    Task<WorkflowView> ChangeAsync(long id, WorkflowInput input, CancellationToken cancellationToken);
}
