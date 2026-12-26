using Fems.Domain.Common;

namespace Fems.Domain.Access;

/// <summary>One thing a user may do. The list is defined in code (PermissionKeys) and copied to this table.</summary>
public sealed class Permission : Entity
{
    public required string Key { get; init; }

    public required string Module { get; set; }

    public required string Description { get; set; }
}
