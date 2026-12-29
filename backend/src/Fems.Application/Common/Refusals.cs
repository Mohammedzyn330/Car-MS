namespace Fems.Application.Common;

/// <summary>The request breaks a business rule. The frontend translates the code.</summary>
/// <param name="field">The form field to correct, if there is one.</param>
public sealed class RuleException(string code, string? field = null) : Exception($"Refused: {code} {field}")
{
    public string Code { get; } = code;

    public string? Field { get; } = field;
}

/// <summary>The record does not exist, or the user may not know that it exists.</summary>
public sealed class NotFoundException() : Exception("The record was not found.");

public sealed class AccessDeniedException() : Exception("The user may not do this.");

public static class RuleCodes
{
    public const string Duplicate = "duplicate";
    public const string ChangedBySomeoneElse = "changed_by_someone_else";
    public const string UnknownReference = "unknown_reference";
    public const string OutsideYourScope = "outside_your_scope";
    public const string DepartmentNotInBranch = "department_not_in_branch";
    public const string EmployeeNoFixed = "employee_no_fixed";
    public const string OwnManager = "own_manager";
    public const string InvalidIban = "invalid_iban";
    public const string WeakPassword = "weak_password";
    public const string SamePassword = "same_password";
    public const string LastAdmin = "last_admin";
    public const string OwnRole = "own_role";
    public const string OwnRolePermissions = "own_role_permissions";
    public const string GiveRoleAgain = "give_role_again";
    public const string OtherAdminNeeded = "other_admin_needed";
    public const string AccessAlreadyDecided = "access_already_decided";
    public const string AlreadyHasRole = "already_has_role";
    public const string OwnBackup = "own_backup";
    public const string YouAsBackup = "you_as_backup";
    public const string OwnEmployeeLink = "own_employee_link";
    public const string BackupOverlaps = "backup_overlaps";
    public const string DateInPast = "date_in_past";
    public const string EndBeforeStart = "end_before_start";
    public const string AlreadyEnded = "already_ended";
    public const string DateInFuture = "date_in_future";
    public const string InvalidPlate = "invalid_plate";
    public const string OdometerDateNeeded = "odometer_date_needed";
    public const string VehicleStillAssigned = "vehicle_still_assigned";
    public const string VehicleNotInUse = "vehicle_not_in_use";
    public const string AlreadyAssigned = "already_assigned";
    public const string AlreadyHasMainUser = "already_has_main_user";
    public const string LateEntryReason = "late_entry_reason";
    public const string LastDayNeeded = "last_day_needed";
    public const string DocumentNameNeeded = "document_name_needed";
    public const string RenewalNotLater = "renewal_not_later";
    public const string OnlyTwoLevels = "only_two_levels";
    public const string InvalidSetting = "invalid_setting";
    public const string FileEmpty = "file_empty";
    public const string FileTooLarge = "file_too_large";
    public const string FileType = "file_type";
    public const string ImportHeadings = "import_headings";
    public const string ImportEmpty = "import_empty";
    public const string ImportChoicesNeeded = "import_choices_needed";
    public const string CompanyHasOtherNumber = "company_has_other_number";
    public const string NoEmployee = "no_employee";
    public const string NotDraft = "not_draft";
    public const string AmountWrong = "amount_wrong";
    public const string NeededToSubmit = "needed_to_submit";
    public const string InvoiceNeeded = "invoice_needed";
    public const string QuotationNeeded = "quotation_needed";
    public const string InvoiceNotForAdvance = "invoice_not_for_advance";
    public const string AdvanceNotSetUp = "advance_not_set_up";
    public const string AboveAdvanceLimit = "above_advance_limit";
    public const string VehicleNotActive = "vehicle_not_active";
    public const string VehicleNotAuthorized = "vehicle_not_authorized";
    public const string RuleNeeded = "rule_needed";
    public const string StepForEveryAmount = "step_for_every_amount";
    public const string AmountRangeWrong = "amount_range_wrong";
    public const string ApproverCannotApprove = "approver_cannot_approve";
    public const string ApproverMissing = "approver_missing";
    public const string NotWaitingForYou = "not_waiting_for_you";
    public const string ReasonNeeded = "reason_needed";
    public const string PermissionNeeded = "permission_needed";
    public const string NotAFine = "not_a_fine";
    public const string FineUndecided = "fine_undecided";
    public const string FineOfEmployee = "fine_of_employee";
    public const string NoQuestion = "no_question";
    public const string NoRoute = "no_route";
    public const string NoApprover = "no_approver";
    public const string PriorityTaken = "priority_taken";
}
