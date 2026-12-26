using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Access;

namespace Fems.Application.Access;

public sealed record RoleInput(
    [Required, MaxLength(100)] string Name,
    [MaxLength(300)] string? Description,
    [Required] IReadOnlyList<string> Permissions,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput;

public sealed record RoleView(
    long Id, string Name, string? Description, IReadOnlyList<string> Permissions, bool IsActive, byte[] RowVersion);

/// <param name="TemporaryPassword">
/// Needed for a new user. For an existing one it replaces a forgotten password. The user must change it at the next login.
/// </param>
public sealed record UserInput(
    [Required, EmailAddress, MaxLength(256)] string Email,
    long? EmployeeId,
    [MaxLength(256)] string? TemporaryPassword,
    bool IsActive,
    byte[]? RowVersion) : IMasterDataInput
{
    /// <summary>Keeps the password out of logs.</summary>
    public override string ToString() => $"{nameof(UserInput)} {{ {Email} }}";
}

/// <param name="Roles">Names of the roles that count today.</param>
/// <param name="PasswordWaiting">A new password waits for a second admin.</param>
public sealed record UserView(
    long Id, string Email, Reference? Employee, IReadOnlyList<string> Roles, bool MustChangePassword, bool IsLocked,
    bool PasswordWaiting, bool IsActive, byte[] RowVersion);

public sealed record UserRoleInput(
    [Range(1, long.MaxValue)] long RoleId, ScopeType ScopeType, long? BranchId, long? DepartmentId,
    DateOnly ValidFrom, DateOnly? ValidTo);

/// <param name="Confirmation">Null when no second admin is needed.</param>
public sealed record UserRoleView(
    long Id, Reference Role, ScopeType ScopeType, Reference? Branch, Reference? Department,
    DateOnly ValidFrom, DateOnly? ValidTo, DateTime? EndedAt, PeriodStatus Status, AccessConfirmation? Confirmation,
    byte[] RowVersion);

public sealed record ApproverBackupInput(
    [Range(1, long.MaxValue)] long BackupUserId, DateOnly ValidFrom, DateOnly? ValidTo);

public sealed record ApproverBackupView(
    long Id, Reference Backup, DateOnly ValidFrom, DateOnly? ValidTo, DateTime? EndedAt, PeriodStatus Status, byte[] RowVersion);
