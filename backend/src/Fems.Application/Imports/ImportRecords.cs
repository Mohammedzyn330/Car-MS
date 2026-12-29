namespace Fems.Application.Imports;

/// <summary>What is wrong with a cell of an import file. The frontend translates it.</summary>
public enum ImportProblem
{
    Required,
    WrongValue,
    ExcelError,
    NotActive,
    TwiceInFile,
    WrongDate,
    DateInFuture,
    EndBeforeStart,

    /// <summary>The person has another employee number in the system, or the number belongs to someone else.</summary>
    OtherEmployeeNo,

    /// <summary>The vehicle belongs to another company than the one chosen for the file.</summary>
    OtherCompany,

    /// <summary>The numbers in the row belong to different vehicles in the system.</summary>
    DifferentVehicles,
    Refused,
}

/// <param name="Row">The row number that Excel shows.</param>
/// <param name="Column">The heading in the file.</param>
public sealed record ImportIssue(int Row, string Column, ImportProblem Problem);

/// <param name="Saved">False for a check, and when there are issues: then nothing was saved.</param>
/// <param name="Unchanged">Employees who are in the system with the same details.</param>
public sealed record EmployeeImportResult(
    bool Saved, int Added, int Changed, int Unchanged, IReadOnlyList<string> NewCompanies,
    IReadOnlyList<string> NewBranches, IReadOnlyList<string> NewDepartments, IReadOnlyList<ImportIssue> Issues);

public interface IEmployeeImportService
{
    /// <summary>
    /// Checks the employee list of HR and, when asked and nothing is wrong, saves all of it at once (decision Q63).
    /// </summary>
    Task<EmployeeImportResult> ImportAsync(Stream content, bool save, CancellationToken cancellationToken);
}

/// <summary>What the Tamm file does not say. Everything but the company is only for vehicles that are new.</summary>
/// <param name="CarTypeId">The type for the plate type "Private Car".</param>
/// <param name="OtherTypeId">The type for all other plate types.</param>
public sealed record TammImportChoices(
    long CompanyId, long? BranchId, long? DepartmentId, long? CarTypeId, long? OtherTypeId);

/// <param name="Expected">The number of vehicles that the top of the file names. Null when it names none.</param>
/// <param name="Rows">The vehicles that are really in the file.</param>
/// <param name="Documents">New Istimara and Fahas dates.</param>
/// <param name="Missing">Plates of vehicles of this company that the file does not have. They stay as they are.</param>
public sealed record TammImportResult(
    bool Saved, int? Expected, int Rows, int Added, int Changed, int Unchanged, int Documents,
    IReadOnlyList<string> Missing, IReadOnlyList<ImportIssue> Issues);

public interface ITammImportService
{
    /// <summary>
    /// Checks the vehicle list as Tamm exports it and, when asked and nothing is wrong, saves all of it at once
    /// (decision Q63). Never changes a driver, branch, department, type or status of a vehicle that is known.
    /// </summary>
    Task<TammImportResult> ImportAsync(
        Stream content, TammImportChoices choices, bool save, CancellationToken cancellationToken);
}
