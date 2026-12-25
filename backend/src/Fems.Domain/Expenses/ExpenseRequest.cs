using Fems.Domain.Common;
using Fems.Domain.Files;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;

namespace Fems.Domain.Expenses;

public enum ExpenseRequestType
{
    Reimbursement,
    Advance,
}

/// <summary>About approval only. Finance and payment have statuses of their own (decision Q20).</summary>
public enum RequestStatus
{
    Draft,
    Submitted,
}

/// <summary>A claim for money. While it is a draft, most of it may still be empty.</summary>
public sealed class ExpenseRequest : Entity
{
    public ExpenseRequestType RequestType { get; init; }

    public RequestStatus RequestStatus { get; set; }

    /// <summary>Who made the request. Only this person sees and changes the draft.</summary>
    public required long RequesterEmployeeId { get; init; }

    public Employee? RequesterEmployee { get; }

    /// <summary>Who used the vehicle. For now always the requester.</summary>
    public required long ActualUserEmployeeId { get; init; }

    public long? VehicleId { get; set; }

    public Vehicle? Vehicle { get; }

    public long? CategoryId { get; set; }

    public ExpenseCategory? Category { get; }

    /// <summary>For an advance: the day the employee expects to pay.</summary>
    public DateOnly? ExpenseDate { get; set; }

    /// <summary>In SAR, VAT included. For an advance: the estimate.</summary>
    public decimal? TotalAmount { get; set; }

    public bool HasVat { get; set; }

    // Worked out by the server from the total. Empty for an advance: its VAT is known only from the invoice.

    /// <summary>The rate that was used, in percent. Empty when there is no VAT.</summary>
    public decimal? VatRate { get; set; }

    /// <summary>The total without VAT.</summary>
    public decimal? TaxableAmount { get; set; }

    public decimal? VatAmount { get; set; }

    public int? Odometer { get; set; }

    public long? SupplierId { get; set; }

    public Vendor? Supplier { get; }

    /// <summary>For a supplier who is not in the list.</summary>
    public string? SupplierName { get; set; }

    public string? Remarks { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? SubmittedAt { get; set; }

    /// <summary>UTC. A deleted draft is hidden, not destroyed.</summary>
    public DateTime? DeletedAt { get; set; }
}

public enum AttachmentKind
{
    Invoice,
    Support,
}

public sealed class ExpenseAttachment : Entity
{
    public required long RequestId { get; init; }

    public ExpenseRequest? Request { get; }

    public required AttachmentKind Kind { get; init; }

    public required long FileId { get; init; }

    public StoredFile? File { get; }

    /// <summary>UTC. Taken off a draft; the file is kept.</summary>
    public DateTime? RemovedAt { get; set; }
}
