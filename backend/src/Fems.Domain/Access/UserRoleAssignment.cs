using Fems.Domain.Common;

namespace Fems.Domain.Access;

public enum ScopeType
{
    All,
    Branch,
    Department,
    Own,
}

/// <summary>Gives a user a role for some data and some time. A user can have several.</summary>
public sealed class UserRoleAssignment : Entity
{
    public required long UserId { get; init; }

    public required long RoleId { get; init; }

    public required ScopeType ScopeType { get; init; }

    /// <summary>Only for the scope Branch.</summary>
    public long? BranchId { get; init; }

    /// <summary>Only for the scope Department.</summary>
    public long? DepartmentId { get; init; }

    /// <summary>First day, in company time.</summary>
    public required DateOnly ValidFrom { get; init; }

    /// <summary>Last day, in company time. Null means no end.</summary>
    public DateOnly? ValidTo { get; set; }
}
