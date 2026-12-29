using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Files;
using Fems.Application.Organization;
using Fems.Domain.Vehicles;

namespace Fems.Application.Vehicles;

/// <summary>For the form, which asks for the last day when the type needs one.</summary>
public sealed record AssignmentTypeReference(long Id, string NameEn, string NameAr, bool RequiresLastDay);

public sealed record VehicleTypeInput(
    [Required, MaxLength(100)] string NameEn,
    [Required, MaxLength(100)] string NameAr,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record VehicleTypeView(long Id, string NameEn, string NameAr, bool IsActive, byte[] RowVersion);

public sealed record CompanyInput(
    [Required, MaxLength(100)] string NameEn,
    [Required, MaxLength(100)] string NameAr,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record CompanyView(long Id, string NameEn, string NameAr, bool IsActive, byte[] RowVersion);

public sealed record VehicleAssignmentTypeInput(
    [Required, MaxLength(100)] string NameEn,
    [Required, MaxLength(100)] string NameAr,
    bool RequiresLastDay,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record VehicleAssignmentTypeView(
    long Id, string NameEn, string NameAr, bool RequiresLastDay, bool IsActive, byte[] RowVersion);

public sealed record VehicleInput(
    [Required, MaxLength(20)] string PlateNumber,
    [Required, MaxLength(50)] string Brand,
    [Required, MaxLength(50)] string Model,
    [Range(1950, 2100)] int Year,
    [MaxLength(30)] string? Color,
    [RegularExpression("^[A-Za-z0-9]{5,17}$")] string? Vin,
    [RegularExpression("^[0-9]{1,20}$")] string? SequenceNumber,
    [Range(1, long.MaxValue)] long VehicleTypeId,
    [Range(1, long.MaxValue)] long CompanyId,
    [Range(1, long.MaxValue)] long BranchId,
    [Range(1, long.MaxValue)] long DepartmentId,
    OwnershipType Ownership,
    VehicleStatus Status,
    [Range(0, 9_999_999)] int? LatestOdometer,
    DateOnly? LatestOdometerDate,
    byte[]? RowVersion) : IMasterDataInput;

/// <param name="HasExpiredDocument">A document that nobody renewed has passed its last day.</param>
public sealed record VehicleView(
    long Id, string VehicleNo, string PlateNumber, string Brand, string Model, int Year, string? Color, string? Vin,
    string? SequenceNumber, LookupReference VehicleType, LookupReference? Company, Reference Branch, Reference Department, OwnershipType Ownership, VehicleStatus Status,
    int? LatestOdometer, DateOnly? LatestOdometerDate, bool HasExpiredDocument, long? PhotoFileId, byte[] RowVersion);

/// <param name="ValidFrom">Nullable only to notice when it is missing.</param>
public sealed record VehicleAssignmentInput(
    [Range(1, long.MaxValue)] long EmployeeId,
    [Range(1, long.MaxValue)] long AssignmentTypeId,
    bool IsPrimary,
    [MaxLength(500)] string? Remarks,
    [Required] DateOnly? ValidFrom,
    DateOnly? ValidTo);

/// <param name="OtherBranch">The employee works in another branch than the vehicle (decision Q45).</param>
public sealed record VehicleAssignmentView(
    long Id, Reference Employee, AssignmentTypeReference AssignmentType, bool IsPrimary, bool OtherBranch,
    string? Remarks,
    DateOnly ValidFrom, DateOnly? ValidTo, DateTime? EndedAt, PeriodStatus Status, byte[] RowVersion);

/// <summary>The type and the expiry day are nullable only to notice when they are missing.</summary>
/// <param name="Name">What it is. Needed for the type Other, ignored for the rest.</param>
/// <param name="RowVersion">Only for a correction.</param>
public sealed record VehicleDocumentInput(
    [Required] VehicleDocumentType? Type,
    [MaxLength(100)] string? Name,
    [MaxLength(150)] string? Provider,
    [MaxLength(100)] string? Reference,
    DateOnly? IssueDate,
    [Required] DateOnly? ExpiryDate,
    long? ResponsibleEmployeeId,
    byte[]? RowVersion);

public enum VehicleDocumentStatus
{
    Valid,
    Expired,

    /// <summary>A newer one took its place.</summary>
    Replaced,
}

public sealed record VehicleDocumentView(
    long Id, VehicleDocumentType Type, string? Name, string? Provider, string? Reference, DateOnly? IssueDate,
    DateOnly ExpiryDate, Reference? ResponsibleEmployee, VehicleDocumentStatus Status, string? FileName, byte[] RowVersion);

/// <param name="NeedsDriver">Only vehicles without a main driver, and those whose driver left the company.</param>
public sealed record VehicleDriverQuery(
    [MaxLength(100)] string? Search, bool NeedsDriver, [Range(1, 1_000_000)] int Page = 1, [Range(1, 100)] int PageSize = 20);

public sealed record DriverReference(long Id, string Name, string EmployeeNo, long BranchId);

/// <param name="Driver">The main driver today.</param>
/// <param name="DriverLeft">The driver does not work here any more, so the vehicle needs another one.</param>
/// <param name="Suggested">The employee with the driver ID of the last Tamm file, when that is not the driver.</param>
public sealed record VehicleDriverView(
    long Id, string PlateNumber, string Brand, string Model, int Year, LookupReference? Company, Reference Branch,
    DriverReference? Driver, bool DriverLeft, DriverReference? Suggested);

/// <param name="MoveVehicle">The vehicle goes to the branch and department of the driver.</param>
/// <param name="Remarks">Needed when the driver is from another branch and the vehicle does not move (decision Q45).</param>
public sealed record VehicleDriverInput(
    [Range(1, long.MaxValue)] long EmployeeId, bool MoveVehicle, [MaxLength(500)] string? Remarks);

/// <summary>Who drives which vehicle, on one page (decision Q64).</summary>
public interface IVehicleDriverService
{
    Task<PagedResult<VehicleDriverView>> ListAsync(VehicleDriverQuery query, CancellationToken cancellationToken);

    /// <summary>Makes this employee the main driver from today. The driver before stays in the history.</summary>
    Task SetAsync(long vehicleId, VehicleDriverInput input, CancellationToken cancellationToken);
}

public interface IVehicleDocumentService
{
    /// <summary>The current documents first, then the replaced ones.</summary>
    Task<IReadOnlyList<VehicleDocumentView>> ListAsync(long vehicleId, CancellationToken cancellationToken);

    /// <summary>Adds a document. When there is one of this kind already, the new one replaces it and the old one stays.</summary>
    Task<VehicleDocumentView> AddAsync(long vehicleId, VehicleDocumentInput input, CancellationToken cancellationToken);

    /// <summary>Corrects a typing mistake in a current document.</summary>
    Task<VehicleDocumentView> CorrectAsync(
        long vehicleId, long id, VehicleDocumentInput input, CancellationToken cancellationToken);
}

/// <summary>The document files and the photo. The same access rules as for the records.</summary>
public interface IVehicleFileService
{
    Task SetDocumentFileAsync(long vehicleId, long documentId, FileUpload upload, CancellationToken cancellationToken);

    Task<FileDownload> OpenDocumentFileAsync(long vehicleId, long documentId, CancellationToken cancellationToken);

    Task SetPhotoAsync(long vehicleId, FileUpload upload, CancellationToken cancellationToken);

    Task<FileDownload> OpenPhotoAsync(long vehicleId, CancellationToken cancellationToken);
}
