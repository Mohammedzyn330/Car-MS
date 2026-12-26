using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;

namespace Fems.Application.Expenses;

/// <param name="ParentId">Empty for a group.</param>
/// <param name="IsFine">Only counts for a group. An item follows its group.</param>
public sealed record ExpenseCategoryInput(
    [Required, MaxLength(100)] string NameEn,
    [Required, MaxLength(100)] string NameAr,
    [MaxLength(300)] string? Description,
    long? ParentId,
    bool VatApplicableByDefault,
    bool RequiresSupplier,
    bool AdvanceNeedsQuotation,
    bool IsFine,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

/// <param name="IsGroupActive">An item cannot be used while its group is switched off. True for a group.</param>
public sealed record ExpenseCategoryView(
    long Id, string NameEn, string NameAr, string? Description, LookupReference? Parent, bool VatApplicableByDefault,
    bool RequiresSupplier, bool AdvanceNeedsQuotation, bool IsFine, int PolicyVersion, bool IsActive, bool IsGroupActive, byte[] RowVersion);
