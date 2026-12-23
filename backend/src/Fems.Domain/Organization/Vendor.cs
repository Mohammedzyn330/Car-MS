using Fems.Domain.Common;

namespace Fems.Domain.Organization;

public enum VendorType
{
    Workshop,
    Supplier,
    Other,
}

public sealed class Vendor : Entity
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public VendorType Type { get; set; }

    public string? VatNumber { get; set; }

    public string? ContactName { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Kept apart from the vendor, because fewer people may see it (decision Q39).</summary>
public sealed class VendorBankDetails : Entity
{
    public required long VendorId { get; init; }

    public string BankName { get; set; } = "";

    public string AccountName { get; set; } = "";

    public string Iban { get; set; } = "";
}
