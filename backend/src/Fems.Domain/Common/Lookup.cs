namespace Fems.Domain.Common;

/// <summary>A choice the admin manages, with a name in both languages.</summary>
public abstract class Lookup : Entity
{
    public string NameEn { get; set; } = "";

    public string NameAr { get; set; } = "";

    public bool IsActive { get; set; } = true;
}
