using Fems.Domain.Common;

namespace Fems.Domain.Expenses;

/// <summary>What money is spent on. A group such as "Fuel" has no parent; its items, such as "Diesel", have one.</summary>
public sealed class ExpenseCategory : Lookup
{
    public long? ParentId { get; set; }

    public ExpenseCategory? Parent { get; set; }

    public string? Description { get; set; }

    /// <summary>A new request starts with VAT or without it (decision Q16).</summary>
    public bool VatApplicableByDefault { get; set; }

    /// <summary>The employee must say which supplier or workshop it was.</summary>
    public bool RequiresSupplier { get; set; }

    /// <summary>An advance needs a price quote before it is sent (decision Q55).</summary>
    public bool AdvanceNeedsQuotation { get; set; }

    /// <summary>Someone must decide who pays a traffic fine (decision Q3). An item always follows its group.</summary>
    public bool IsFine { get; set; }

    /// <summary>Goes up with every change. A request keeps the number, so it is clear which rules applied to it.</summary>
    public int PolicyVersion { get; set; } = 1;
}
