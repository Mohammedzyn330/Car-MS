using Fems.Domain.Common;
using Fems.Domain.Organization;

namespace Fems.Domain.Vehicles;

/// <summary>An employee may use a vehicle on these days. Several employees may share one vehicle.</summary>
public sealed class VehicleAssignment : DatedRecord
{
    public required long VehicleId { get; init; }

    public required long EmployeeId { get; init; }

    public Employee? Employee { get; }

    public required long AssignmentTypeId { get; init; }

    public VehicleAssignmentType? AssignmentType { get; }

    /// <summary>The main user. A vehicle has at most one at a time.</summary>
    public required bool IsPrimary { get; init; }

    public string? Remarks { get; init; }
}
