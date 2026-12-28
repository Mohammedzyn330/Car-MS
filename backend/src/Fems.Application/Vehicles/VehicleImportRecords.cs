namespace Fems.Application.Vehicles;

/// <summary>What is wrong with a cell of the import file. The frontend translates it.</summary>
public enum ImportProblem
{
    Required,
    WrongValue,
    ExcelError,
    NotInList,
    TwiceInFile,
    AlreadyInSystem,
    WrongDate,
    DateInFuture,
    EndBeforeStart,
    ExpiryNeeded,
    OdometerIncomplete,
    DepartmentNotInBranch,
    OtherBranchReason,
    UnknownEmployee,
    VehicleNotInUse,
    Refused,
}

/// <param name="Row">The row number that Excel shows.</param>
/// <param name="Column">The heading in the template.</param>
public sealed record ImportIssue(string Sheet, int Row, string Column, ImportProblem Problem);

/// <param name="Saved">False for a check, and when there are issues: then nothing was saved.</param>
/// <param name="KnownEmployees">Employees of the file who are in the system already. They stay as they are.</param>
public sealed record VehicleImportResult(
    bool Saved, int Vehicles, int Drivers, int Documents, int NewEmployees, int KnownEmployees,
    IReadOnlyList<string> NewCompanies, IReadOnlyList<string> NewVehicleTypes, IReadOnlyList<string> NewBranches,
    IReadOnlyList<string> NewDepartments, IReadOnlyList<ImportIssue> Issues);

public interface IVehicleImportService
{
    /// <summary>
    /// Checks the filled-in template and, when asked and nothing is wrong, saves all of it at once (decision Q62).
    /// </summary>
    Task<VehicleImportResult> ImportAsync(Stream content, bool save, CancellationToken cancellationToken);
}
