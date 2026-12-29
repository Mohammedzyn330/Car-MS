using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Common;
using Fems.Domain.Expenses;
using Fems.Domain.Files;
using Fems.Domain.Organization;
using Fems.Domain.Settings;
using Fems.Domain.Users;
using Fems.Domain.Vehicles;

namespace Fems.Infrastructure.Audit;

/// <summary>What the audit log says about each kind of record. A test fails when a new table is missing here.</summary>
public static class AuditCatalog
{
    public const string Masked = "***";

    /// <summary>The fields that together name a record. A link to another record becomes the name of that record.</summary>
    public static IReadOnlyDictionary<Type, string[]> Names { get; } = new Dictionary<Type, string[]>
    {
        [typeof(User)] = [nameof(User.Email)],
        [typeof(Role)] = [nameof(Role.Name)],
        [typeof(UserRoleAssignment)] = [nameof(UserRoleAssignment.UserId), nameof(UserRoleAssignment.RoleId)],
        [typeof(ApproverBackup)] = [nameof(ApproverBackup.UserId), nameof(ApproverBackup.BackupUserId)],
        [typeof(SystemSetting)] = [nameof(SystemSetting.Key)],
        [typeof(Branch)] = [nameof(Branch.Name), nameof(Branch.Code)],
        [typeof(Department)] = [nameof(Department.Name), nameof(Department.Code)],
        [typeof(Employee)] = [nameof(Employee.Name), nameof(Employee.EmployeeNo)],
        [typeof(Vendor)] = [nameof(Vendor.Name), nameof(Vendor.Code)],
        [typeof(VendorBankDetails)] = [nameof(VendorBankDetails.VendorId)],
        [typeof(VehicleType)] = [nameof(Lookup.NameEn), nameof(Lookup.NameAr)],
        [typeof(Company)] = [nameof(Lookup.NameEn), nameof(Lookup.NameAr)],
        [typeof(VehicleAssignmentType)] = [nameof(Lookup.NameEn), nameof(Lookup.NameAr)],
        [typeof(ExpenseCategory)] = [nameof(Lookup.NameEn), nameof(Lookup.NameAr)],
        [typeof(Vehicle)] = [nameof(Vehicle.PlateNumber), nameof(Vehicle.VehicleNo)],
        [typeof(VehicleAssignment)] = [nameof(VehicleAssignment.VehicleId), nameof(VehicleAssignment.EmployeeId)],
        [typeof(VehicleDocument)] = [nameof(VehicleDocument.VehicleId), nameof(VehicleDocument.Type)],
        [typeof(StoredFile)] = [nameof(StoredFile.OriginalName)],
        [typeof(ExpenseRequest)] = [nameof(ExpenseRequest.RequesterEmployeeId), nameof(ExpenseRequest.CategoryId)],
        [typeof(ExpenseAttachment)] = [nameof(ExpenseAttachment.FileId)],
        [typeof(ApprovalHistory)] = [nameof(ApprovalHistory.RequestId), nameof(ApprovalHistory.StepOrder)],
        [typeof(ApprovalWorkflow)] = [nameof(ApprovalWorkflow.Name)],
        [typeof(ApprovalWorkflowRule)] = [nameof(ApprovalWorkflowRule.WorkflowId), nameof(ApprovalWorkflowRule.Priority)],
        [typeof(ApprovalWorkflowStep)] = [nameof(ApprovalWorkflowStep.WorkflowId), nameof(ApprovalWorkflowStep.StepOrder)],
    };

    /// <summary>The list of permissions comes from the program. The permissions of a role are logged with the role.</summary>
    public static IReadOnlySet<Type> LoggedElsewhere { get; } =
        new HashSet<Type>
        {
            typeof(Permission), typeof(RolePermission),
            // A version is itself a history that cannot be changed; the number is logged with its request.
            typeof(ExpenseRequestVersion), typeof(RequestNumberSequence),
            // The route is worked out when a request is sent, and is itself the record of that.
            typeof(ApprovalRouteSnapshot), typeof(ApprovalStep), typeof(ApprovalStepApprover),
        };

    private static readonly HashSet<string> Technical =
    [
        nameof(Entity.Id), nameof(Entity.CreatedAt), nameof(Entity.CreatedBy), nameof(Entity.UpdatedAt),
        nameof(Entity.UpdatedBy), nameof(Entity.RowVersion),
        nameof(User.NormalizedEmail), nameof(ExpenseRequest.InvoiceNumberKey), nameof(User.SecurityStamp), nameof(Vehicle.PlateKey),
        nameof(ApprovalHistory.StepId), // Its number is logged.
        nameof(StoredFile.StoragePath), nameof(StoredFile.Sha256),
        // Every wrong password changes these; the failed login itself is in the log.
        nameof(User.AccessFailedCount), nameof(User.LockoutEnd),
    ];

    /// <summary>The log says that these changed, but not what they are.</summary>
    private static readonly HashSet<(Type, string)> Secret =
    [
        (typeof(User), nameof(User.PasswordHash)),
        (typeof(User), nameof(User.PendingPasswordHash)),
        (typeof(VendorBankDetails), nameof(VendorBankDetails.BankName)),
        (typeof(VendorBankDetails), nameof(VendorBankDetails.AccountName)),
    ];

    public static bool IsLogged(string property) => !Technical.Contains(property);

    /// <summary>The text for the log. Null when the field is empty.</summary>
    public static string? ToText(Type type, string property, object? value) => value switch
    {
        null or "" => null,
        _ when Secret.Contains((type, property)) => Masked,
        string iban when type == typeof(VendorBankDetails) && property == nameof(VendorBankDetails.Iban) =>
            Masked + (iban.Length > 4 ? iban[^4..] : ""), // Decision Q43.
        string id when property is nameof(Employee.NationalId) or nameof(Vehicle.TammDriverId) =>
            Masked + (id.Length > 4 ? id[^4..] : ""),
        bool yes => yes ? "true" : "false",
        DateOnly day => day.ToString("yyyy-MM-dd", null),
        DateTime moment => DateTime.SpecifyKind(moment, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", null),
        IFormattable other => other.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };
}
