using Fems.Domain.Common;

namespace Fems.Domain.Vehicles;

/// <summary>For example car, van or truck.</summary>
public sealed class VehicleType : Lookup;

/// <summary>The company of the group that a vehicle belongs to (decision Q61).</summary>
public sealed class Company : Lookup
{
    /// <summary>The number at the top of the Tamm files of this company, so the import knows whose file it is (decision Q65).</summary>
    public string? MoiNumber { get; set; }
}

/// <summary>For example permanent, temporary or pool.</summary>
public sealed class VehicleAssignmentType : Lookup
{
    /// <summary>An assignment of this type cannot stay open without an end.</summary>
    public bool RequiresLastDay { get; set; }
}
