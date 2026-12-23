using Fems.Domain.Common;

namespace Fems.Domain.Organization;

public sealed class Department : Entity
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>Null means the department works for all branches.</summary>
    public long? BranchId { get; set; }

    public Branch? Branch { get; }

    public long? ManagerEmployeeId { get; set; }

    public Employee? Manager { get; }

    public bool IsActive { get; set; } = true;
}
