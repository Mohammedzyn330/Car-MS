using Fems.Domain.Common;

namespace Fems.Domain.Organization;

public enum EmploymentStatus
{
    Active,
    OnLeave,
    Left,
}

public sealed class Employee : Entity
{
    public string EmployeeNo { get; set; } = "";

    public string Name { get; set; } = "";

    public long BranchId { get; set; }

    public Branch? Branch { get; }

    public long DepartmentId { get; set; }

    public Department? Department { get; }

    public string JobTitle { get; set; } = "";

    public string Mobile { get; set; } = "";

    public string? Email { get; set; }

    public EmploymentStatus EmploymentStatus { get; set; }

    public long? ReportingManagerId { get; set; }

    public Employee? ReportingManager { get; }

    public bool WhatsAppOptIn { get; private set; }

    /// <summary>UTC. When the employee agreed to WhatsApp messages.</summary>
    public DateTime? WhatsAppConsentAt { get; private set; }

    public void SetWhatsAppOptIn(bool optIn, DateTime utcNow)
    {
        if (optIn == WhatsAppOptIn) return; // Keeps the date of the first consent.
        WhatsAppOptIn = optIn;
        WhatsAppConsentAt = optIn ? utcNow : null;
    }
}
