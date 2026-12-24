using Fems.Domain.Common;
using Fems.Domain.Files;
using Fems.Domain.Organization;

namespace Fems.Domain.Vehicles;

public enum VehicleDocumentType
{
    /// <summary>Vehicle registration.</summary>
    Istimara,

    /// <summary>Periodic inspection.</summary>
    Fahas,
    Insurance,
    Other,
}

/// <summary>A renewal is a new document; the old one stays as history.</summary>
public sealed class VehicleDocument : Entity
{
    public required long VehicleId { get; init; }

    public VehicleDocumentType Type { get; set; }

    /// <summary>What it is. Only for the type Other.</summary>
    public string? Name { get; set; }

    public string? Provider { get; set; }

    public string? Reference { get; set; }

    public DateOnly? IssueDate { get; set; }

    public DateOnly ExpiryDate { get; set; }

    public long? ResponsibleEmployeeId { get; set; }

    public Employee? ResponsibleEmployee { get; }

    public long? FileId { get; set; }

    public StoredFile? File { get; }

    /// <summary>False when a newer document replaced it.</summary>
    public bool IsCurrent { get; set; } = true;
}
