using Fems.Domain.Common;
using Fems.Domain.Vehicles;

namespace Fems.Domain.Organization;

public enum EmploymentStatus
{
    Active,
    OnLeave,
    Left,
}

public sealed class Employee : Entity
{
    /// <summary>The permanent code, for example EMP-0001. It never changes.</summary>
    public string EmployeeNo { get; set; } = "";

    public string Name { get; set; } = "";

    public string? NameAr { get; set; }

    /// <summary>The Iqama or Saudi ID number. The import finds the person by it, so two people never share one.</summary>
    public string? NationalId { get; set; }

    /// <summary>Who employs the person. Empty on employees from before this was asked.</summary>
    public long? CompanyId { get; set; }

    public Company? Company { get; }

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
