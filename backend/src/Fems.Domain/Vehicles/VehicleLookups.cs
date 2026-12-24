using Fems.Domain.Common;

namespace Fems.Domain.Vehicles;

/// <summary>A choice the admin manages, with a name in both languages.</summary>
public abstract class Lookup : Entity
{
    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

/// <summary>For example car, van or truck.</summary>
public sealed class VehicleType : Lookup;

/// <summary>For example permanent, temporary or pool.</summary>
public sealed class VehicleAssignmentType : Lookup
{
    /// <summary>An assignment of this type cannot stay open without an end.</summary>
    public bool RequiresLastDay { get; set; }
}
