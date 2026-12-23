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
    public const string OwnManager = "own_manager";
    public const string InvalidIban = "invalid_iban";
}
