using Fems.Domain.Common;

namespace Fems.Domain.Organization;

public sealed class Branch : Entity
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string? Address { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public long? ManagerEmployeeId { get; set; }

    public Employee? Manager { get; }

    public bool IsActive { get; set; } = true;
}
