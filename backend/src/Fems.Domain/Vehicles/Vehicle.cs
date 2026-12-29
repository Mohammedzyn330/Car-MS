using Fems.Domain.Common;
using Fems.Domain.Organization;

namespace Fems.Domain.Vehicles;

public enum VehicleStatus
{
    Active,
    UnderMaintenance,
    Unavailable,
    Inactive,
    Disposed,
}

public enum OwnershipType
{
    Company,
    Leased,
    Other,
}

public sealed class Vehicle : Entity
{
    /// <summary>Made by the database from the id, for example VEH-000012.</summary>
    public string VehicleNo { get; private set; } = "";

    /// <summary>As the user wrote it.</summary>
    public string PlateNumber { get; private set; } = "";

    /// <summary>The plate without spaces and capitals, so the same plate is found however it was written.</summary>
    public string PlateKey { get; private set; } = "";

    public string Brand { get; set; } = "";

    public string Model { get; set; } = "";

    public int Year { get; set; }

    public string? Color { get; set; }

    public string? Vin { get; set; }

    /// <summary>The number of the traffic department. It stays when the plate changes, so the Tamm import finds the vehicle by it.</summary>
    public string? SequenceNumber { get; set; }

    /// <summary>The ID number of the actual driver in the last Tamm file. Only suggests a driver (decision Q64).</summary>
    public string? TammDriverId { get; set; }

    public long VehicleTypeId { get; set; }

    public VehicleType? VehicleType { get; }

    /// <summary>Empty only on vehicles from before there were companies.</summary>
    public long? CompanyId { get; set; }

    public Company? Company { get; }

    public long BranchId { get; set; }

    public Branch? Branch { get; }

    public long DepartmentId { get; set; }

    public Department? Department { get; }

    public OwnershipType Ownership { get; set; }

    public long? PhotoFileId { get; set; }

    public VehicleStatus Status { get; set; }

    /// <summary>In kilometres.</summary>
    public int? LatestOdometer { get; set; }

    public DateOnly? LatestOdometerDate { get; set; }

    public void SetPlate(string plate)
    {
        PlateNumber = plate.Trim();
        PlateKey = ToPlateKey(plate);
    }

    /// <summary>Only letters and digits, in capitals. Arabic digits become 0 to 9. Empty when nothing is left.</summary>
    public static string ToPlateKey(string plate) => TextKey.Of(plate);
}
