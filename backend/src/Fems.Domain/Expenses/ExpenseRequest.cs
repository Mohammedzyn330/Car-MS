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

    /// <summary>Sent; no approver has decided yet.</summary>
    Submitted,

    /// <summary>At least one approver agreed, and another one still has to.</summary>
    PendingApproval,

    /// <summary>An approver sent it back to the employee.</summary>
    CorrectionRequired,

    /// <summary>Corrected and sent again; no approver has decided since.</summary>
    Resubmitted,

    /// <summary>Everyone agreed. This is not a payment.</summary>
    Approved,

    Rejected,
}

/// <summary>Who pays a traffic fine (decision Q3).</summary>
public enum FineLiability
{
    Undecided,
    UnderInvestigation,
    CompanyCost,
    EmployeeLiability,
}

public static class RequestStatusExtensions
{
    public static bool WaitsForApproval(this RequestStatus status) =>
        status is RequestStatus.Submitted or RequestStatus.PendingApproval or RequestStatus.Resubmitted;
}

/// <summary>A claim for money. While it is a draft, most of it may still be empty.</summary>
public sealed class ExpenseRequest : Entity
{
    public ExpenseRequestType RequestType { get; init; }

    /// <summary>For example REQ-2026-000123. Given when the request is sent; a draft has none.</summary>
    public string? RequestNo { get; set; }

    /// <summary>Which version of the content was sent last. 0 for a draft.</summary>
    public int CurrentVersion { get; set; }

    // The category as it was when the request was sent, so a later change of the category does not change history.
    public string? CategoryNameEn { get; set; }

    public string? CategoryNameAr { get; set; }

    public int? CategoryPolicyVersion { get; set; }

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

    /// <summary>The number printed on the receipt, as typed.</summary>
    public string? InvoiceNumber { get; set; }

    /// <summary>The number as it is compared. See <see cref="TextKey"/>.</summary>
    public string? InvoiceNumberKey { get; set; }

    public DateOnly? InvoiceDate { get; set; }

    /// <summary>The employee has no receipt. Only someone with a permission of its own can allow that (decision Q18).</summary>
    public bool IsInvoiceException { get; set; }

    /// <summary>Why there is no receipt. Always there once it is sent.</summary>
    public string? InvoiceExceptionReason { get; set; }

    /// <summary>Empty when it is not about a traffic fine.</summary>
    public FineLiability? FineLiability { get; set; }

    /// <summary>Set when sent: the receipt looks like one that was sent before. Someone has to look.</summary>
    public bool DuplicateSuspected { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? SubmittedAt { get; set; }

    /// <summary>UTC. A deleted draft is hidden, not destroyed.</summary>
    public DateTime? DeletedAt { get; set; }
}

/// <summary>What was sent, kept as it was. A row is never changed or deleted.</summary>
public sealed class ExpenseRequestVersion : Entity
{
    public required long RequestId { get; init; }

    public ExpenseRequest? Request { get; }

    public required int VersionNo { get; init; }

    /// <summary>The request and its files at that moment, as JSON.</summary>
    public required string Content { get; init; }
}

/// <summary>The last request number that was given in a year.</summary>
public sealed class RequestNumberSequence : Entity
{
    public required int Year { get; init; }

    public int LastNumber { get; set; }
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
