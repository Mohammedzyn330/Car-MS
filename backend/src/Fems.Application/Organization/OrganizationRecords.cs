using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;

namespace Fems.Application.Organization;

/// <summary>Another record, shown by its name.</summary>
public sealed record Reference(long Id, string Name);

public sealed record EmployeeReference(long Id, string Name, long BranchId);

public static class Formats
{
    /// <summary>An Iqama number starts with 2, a Saudi ID number with 1.</summary>
    public const string NationalId = "^[12][0-9]{9}$";

    public const string Phone = @"^\+?[0-9 ]{8,20}$";

    /// <summary>A Saudi VAT number: 15 digits that start and end with 3.</summary>
    public const string VatNumber = @"^3[0-9]{13}3$";
}

public sealed record BranchInput(
    [Required, MaxLength(20)] string Code,
    [Required, MaxLength(150)] string Name,
    [MaxLength(300)] string? Address,
    [RegularExpression(Formats.Phone)] string? Phone,
    [EmailAddress, MaxLength(256)] string? Email,
    long? ManagerId,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record BranchView(
    long Id, string Code, string Name, string? Address, string? Phone, string? Email,
    Reference? Manager, bool IsActive, byte[] RowVersion);

public sealed record DepartmentInput(
    [Required, MaxLength(20)] string Code,
    [Required, MaxLength(150)] string Name,
    long? BranchId,
    long? ManagerId,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record DepartmentView(
    long Id, string Code, string Name, Reference? Branch, Reference? Manager, bool IsActive, byte[] RowVersion);

/// <param name="EmployeeNo">Empty for a new employee gives the next free code. It cannot change afterwards.</param>
public sealed record EmployeeInput(
    [MaxLength(20)] string? EmployeeNo,
    [Required, MaxLength(150)] string Name,
    [MaxLength(150)] string? NameAr,
    [RegularExpression(Formats.NationalId)] string? NationalId,
    long? CompanyId,
    [Range(1, long.MaxValue)] long BranchId,
    [Range(1, long.MaxValue)] long DepartmentId,
    [Required, MaxLength(100)] string JobTitle,
    [Required, RegularExpression(Formats.Phone)] string Mobile,
    [EmailAddress, MaxLength(256)] string? Email,
    EmploymentStatus EmploymentStatus,
    long? ReportingManagerId,
    bool WhatsAppOptIn,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record EmployeeView(
    long Id, string EmployeeNo, string Name, string? NameAr, string? NationalId, LookupReference? Company, Reference Branch, Reference Department, string JobTitle, string Mobile,
    string? Email, EmploymentStatus EmploymentStatus, Reference? ReportingManager, bool WhatsAppOptIn,
    byte[] RowVersion);

public sealed record VendorInput(
    [Required, MaxLength(20)] string Code,
    [Required, MaxLength(150)] string Name,
    VendorType Type,
    [RegularExpression(Formats.VatNumber)] string? VatNumber,
    [MaxLength(150)] string? ContactName,
    [RegularExpression(Formats.Phone)] string? Phone,
    [EmailAddress, MaxLength(256)] string? Email,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record VendorView(
    long Id, string Code, string Name, VendorType Type, string? VatNumber, string? ContactName, string? Phone,
    string? Email, bool IsActive, byte[] RowVersion);

public sealed record VendorBankInput(
    [Required, MaxLength(150)] string BankName,
    [Required, MaxLength(150)] string AccountName,
    [Required, MaxLength(50)] string Iban,
    byte[]? RowVersion);

public sealed record VendorBankView(string BankName, string AccountName, string Iban, byte[] RowVersion);

public interface IVendorBankService
{
    /// <summary>Null when nothing is saved yet.</summary>
    Task<VendorBankView?> GetAsync(long vendorId, CancellationToken cancellationToken);

    Task<VendorBankView> SaveAsync(long vendorId, VendorBankInput input, CancellationToken cancellationToken);
}

/// <summary>Short lists of active records to choose from in a form.</summary>
public interface IPickListService
{
    Task<IReadOnlyList<Reference>> BranchesAsync(string? search, CancellationToken cancellationToken);

    /// <param name="branchId">Only departments that work for this branch.</param>
    Task<IReadOnlyList<Reference>> DepartmentsAsync(string? search, long? branchId, CancellationToken cancellationToken);

    Task<IReadOnlyList<EmployeeReference>> EmployeesAsync(string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<Reference>> RolesAsync(string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<Reference>> UsersAsync(string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<LookupReference>> VehicleTypesAsync(string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<LookupReference>> CompaniesAsync(string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<AssignmentTypeReference>> VehicleAssignmentTypesAsync(
        string? search, CancellationToken cancellationToken);

    /// <summary>The groups, not the items below them.</summary>
    Task<IReadOnlyList<LookupReference>> ExpenseCategoryGroupsAsync(string? search, CancellationToken cancellationToken);
}
