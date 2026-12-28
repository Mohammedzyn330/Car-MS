using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

internal sealed record PlannedEmployee(ImportRow Row, ImportChoice Branch, ImportChoice Department, EmployeeInput Input, string? ManagerNo);

/// <param name="DriverNo">The number of the employee who is the main driver.</param>
internal sealed record PlannedVehicle(
    ImportRow Row, ImportChoice Company, ImportChoice Type, ImportChoice Branch, ImportChoice Department,
    VehicleInput Input, IReadOnlyList<VehicleDocumentInput> Documents, string? DriverNo, string? DriverRemarks);

/// <summary>Reads the import file and compares it with the system. Changes nothing.</summary>
internal sealed class VehicleImportPlan
{
    private const string Vehicles = "Vehicles", Employees = "Employees", Lists = "Lists";

    private static readonly Dictionary<string, string[]> Headings = new()
    {
        [Vehicles] =
        [
            "Plate number", "Company", "Vehicle type", "Brand", "Model", "Year", "Color", "Chassis number (VIN)",
            "Sequence number", "Branch", "Department", "Who owns it", "Status", "Odometer (km)", "Odometer date",
            "Istimara issue date", "Istimara expiry date", "Fahas expiry date", "Insurance company",
            "Insurance policy number", "Insurance expiry date", "Main driver (employee number)", "Driver remarks",
        ],
        [Employees] =
        [
            "Employee number", "Name", "Mobile", "Email", "Branch", "Department", "Job title", "Status",
            "Reports to (employee number)",
        ],
        [Lists] =
        [
            "Company", "Branch", "Branch code", "Department", "Department code", "Only for branch (empty = all)", "Vehicle type",
        ],
    };

    // The template is in English only, so these are not translated.
    private static readonly Dictionary<string, VehicleStatus> VehicleStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["In use"] = VehicleStatus.Active, ["In maintenance"] = VehicleStatus.UnderMaintenance,
        ["Not available"] = VehicleStatus.Unavailable, ["Inactive"] = VehicleStatus.Inactive,
        ["Sold or scrapped"] = VehicleStatus.Disposed,
    };

    private static readonly Dictionary<string, OwnershipType> Owners = new(StringComparer.OrdinalIgnoreCase)
    {
        ["The company"] = OwnershipType.Company, ["Leased"] = OwnershipType.Leased, ["Other"] = OwnershipType.Other,
    };

    private static readonly Dictionary<string, EmploymentStatus> EmployeeStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Working"] = EmploymentStatus.Active, ["On leave"] = EmploymentStatus.OnLeave,
        ["Left the company"] = EmploymentStatus.Left,
    };

    /// <summary>For checking an input before the company, branch and so on are saved.</summary>
    private const long NotSavedYet = 1;

    private readonly DateOnly _today;
    private readonly IReadOnlyDictionary<string, ImportSheet> _file;
    private readonly List<ImportIssue> _issues;
    private readonly List<ImportChoice> _knownBranches;
    private readonly List<ImportChoice> _knownDepartments;
    private readonly HashSet<string> _branchCodes;
    private readonly HashSet<string> _departmentCodes;
    private readonly List<ImportChoice> _newDepartments = [];
    private readonly ImportChoices _companies;
    private readonly ImportChoices _types;
    private readonly ImportChoices _branches;

    private sealed record KnownLookup(long Id, string NameEn, string NameAr, bool IsActive);

    private sealed record KnownPlace(long Id, string Name, string Code, bool IsActive, long? BranchId);

    private VehicleImportPlan(
        DateOnly today, IReadOnlyDictionary<string, ImportSheet> file, List<ImportIssue> issues,
        List<KnownLookup> companies, List<KnownLookup> types, List<KnownPlace> branches, List<KnownPlace> departments)
    {
        (_today, _file, _issues) = (today, file, issues);
        _knownBranches = [.. branches.Select(b => new ImportChoice(b.Name, b.Id, b.IsActive))];
        var branchById = _knownBranches.ToDictionary(b => b.Id);
        _knownDepartments =
        [
            .. departments.Select(d => new ImportChoice(d.Name, d.Id, d.IsActive)
            {
                Branch = d.BranchId is { } id ? branchById[id] : null,
            }),
        ];
        _branchCodes = branches.Select(b => b.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _departmentCodes = departments.Select(d => d.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _companies = new ImportChoices(Names(companies), name => AddLookup("Company", name));
        _types = new ImportChoices(Names(types), name => AddLookup("Vehicle type", name));
        _branches = new ImportChoices(_knownBranches.Select(b => (b.Name, b)), AddBranch);
    }

    public IReadOnlyList<ImportIssue> Issues => _issues;

    public IEnumerable<ImportChoice> NewCompanies => _companies.Added;

    public IEnumerable<ImportChoice> NewTypes => _types.Added;

    public IEnumerable<ImportChoice> NewBranches => _branches.Added;

    public IReadOnlyList<ImportChoice> NewDepartments => _newDepartments;

    public List<PlannedEmployee> NewEmployees { get; } = [];

    /// <summary>The employees that rows of the file name and the system has, by number.</summary>
    public Dictionary<string, long> KnownEmployees { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int KnownEmployeesInFile { get; private set; }

    public List<PlannedVehicle> NewVehicles { get; } = [];

    public static async Task<VehicleImportPlan> CreateAsync(
        FemsDbContext db, Stream content, DateOnly today, CancellationToken cancellationToken)
    {
        var issues = new List<ImportIssue>();
        using var copy = new MemoryStream(); // The stream of an upload fails in its own way on a file that is no Excel file.
        await content.CopyToAsync(copy, cancellationToken);
        copy.Position = 0;
        var file = ImportSheet.Read(copy, Headings, issues);
        if (file[Vehicles].Rows.Count == 0 && file[Employees].Rows.Count == 0) throw new RuleException(RuleCodes.ImportEmpty);

        var plan = new VehicleImportPlan(
            today, file, issues,
            await db.Set<Company>().OrderBy(l => l.Id)
                .Select(l => new KnownLookup(l.Id, l.NameEn, l.NameAr, l.IsActive)).ToListAsync(cancellationToken),
            await db.Set<VehicleType>().OrderBy(l => l.Id)
                .Select(l => new KnownLookup(l.Id, l.NameEn, l.NameAr, l.IsActive)).ToListAsync(cancellationToken),
            await db.Set<Branch>().OrderBy(b => b.Id)
                .Select(b => new KnownPlace(b.Id, b.Name, b.Code, b.IsActive, null)).ToListAsync(cancellationToken),
            await db.Set<Department>().OrderBy(d => d.Id)
                .Select(d => new KnownPlace(d.Id, d.Name, d.Code, d.IsActive, d.BranchId)).ToListAsync(cancellationToken));
        var branchOf = await plan.PlanEmployeesAsync(db, cancellationToken);
        await plan.PlanVehiclesAsync(db, branchOf, cancellationToken);
        return plan;
    }

    /// <returns>The branch of everyone who can be a driver, by employee number.</returns>
    private async Task<Dictionary<string, ImportChoice?>> PlanEmployeesAsync(FemsDbContext db, CancellationToken cancellationToken)
    {
        var rows = _file[Employees].Rows;
        string[] numbers =
        [
            .. rows.SelectMany(r => new[] { r.Text("Employee number"), r.Text("Reports to (employee number)") })
                .Concat(_file[Vehicles].Rows.Select(r => r.Text("Main driver (employee number)")))
                .OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        var known = await db.Set<Employee>().Where(e => numbers.Contains(e.EmployeeNo))
            .Select(e => new { e.Id, e.EmployeeNo, e.BranchId, e.EmploymentStatus }).ToListAsync(cancellationToken);

        var branchOf = new Dictionary<string, ImportChoice?>(StringComparer.OrdinalIgnoreCase);
        foreach (var employee in known)
        {
            KnownEmployees[employee.EmployeeNo] = employee.Id;
            if (employee.EmploymentStatus != EmploymentStatus.Left)
            {
                branchOf[employee.EmployeeNo] = _knownBranches.Single(b => b.Id == employee.BranchId);
            }
        }

        var inFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var number = row.Needed("Employee number");
            if (number is not null && !inFile.Add(number)) row.Refuse("Employee number", ImportProblem.TwiceInFile);
            else if (number is not null && KnownEmployees.ContainsKey(number)) KnownEmployeesInFile++;
            else PlanEmployee(row, number, branchOf);
        }

        foreach (var row in rows)
        {
            if (row.Text("Reports to (employee number)") is not { } manager) continue;
            if (!inFile.Contains(manager) && !KnownEmployees.ContainsKey(manager))
            {
                row.Refuse("Reports to (employee number)", ImportProblem.UnknownEmployee);
            }
            else if (string.Equals(manager, row.Text("Employee number"), StringComparison.OrdinalIgnoreCase))
            {
                row.Refuse("Reports to (employee number)", ImportProblem.WrongValue);
            }
        }

        return branchOf;
    }

    private void PlanEmployee(ImportRow row, string? number, Dictionary<string, ImportChoice?> branchOf)
    {
        var branch = _branches.Find(row, "Branch");
        var department = FindDepartment(row, branch);
        var status = Choose(row, "Status", EmployeeStatuses);
        var mobile = row.Needed("Mobile");
        if (mobile is { Length: 9 } && mobile[0] == '5') mobile = "0" + mobile; // Excel drops the first 0 of a number.

        var input = new EmployeeInput(
            number ?? "", row.Needed("Name") ?? "", NotSavedYet, NotSavedYet, row.Needed("Job title") ?? "", mobile ?? "",
            row.Text("Email"), status, null, WhatsAppOptIn: false, null);
        Check(row, input, new()
        {
            [nameof(input.EmployeeNo)] = "Employee number", [nameof(input.Name)] = "Name",
            [nameof(input.JobTitle)] = "Job title", [nameof(input.Mobile)] = "Mobile", [nameof(input.Email)] = "Email",
        });
        // Also when the row has a mistake, so the vehicles of this driver do not get one too.
        if (number is not null && status != EmploymentStatus.Left) branchOf[number] = branch;
        if (branch is null || department is null) return;
        NewEmployees.Add(new PlannedEmployee(row, branch, department, input, row.Text("Reports to (employee number)")));
    }

    private async Task PlanVehiclesAsync(
        FemsDbContext db, Dictionary<string, ImportChoice?> branchOf, CancellationToken cancellationToken)
    {
        var rows = _file[Vehicles].Rows;
        string[] plates = [.. rows.Select(r => r.Text("Plate number")).OfType<string>().Select(Vehicle.ToPlateKey).Distinct()];
        string[] vins = [.. rows.Select(VinOf).OfType<string>().Distinct()];
        var knownPlates = (await db.Set<Vehicle>().Where(v => v.Status != VehicleStatus.Disposed && plates.Contains(v.PlateKey))
            .Select(v => v.PlateKey).ToListAsync(cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var knownVins = (await db.Set<Vehicle>().Where(v => vins.Contains(v.Vin!))
            .Select(v => v.Vin!).ToListAsync(cancellationToken)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var (platesInFile, vinsInFile) = (new HashSet<string>(), new HashSet<string>());
        foreach (var row in rows)
        {
            if (row.Needed("Plate number") is { } plate)
            {
                CheckUnique(row, "Plate number", Vehicle.ToPlateKey(plate), knownPlates, platesInFile);
            }

            if (VinOf(row) is { } vin) CheckUnique(row, "Chassis number (VIN)", vin, knownVins, vinsInFile);
            PlanVehicle(row, branchOf);
        }
    }

    private void PlanVehicle(ImportRow row, Dictionary<string, ImportChoice?> branchOf)
    {
        var (company, type) = (_companies.Find(row, "Company"), _types.Find(row, "Vehicle type"));
        var branch = _branches.Find(row, "Branch");
        var department = FindDepartment(row, branch);
        row.Needed("Year");

        var (odometer, odometerDate) = (row.Whole("Odometer (km)"), row.Date("Odometer date"));
        if (odometer is null != odometerDate is null)
        {
            row.Refuse(odometer is null ? "Odometer (km)" : "Odometer date", ImportProblem.OdometerIncomplete);
        }

        if (odometerDate > _today) row.Refuse("Odometer date", ImportProblem.DateInFuture);

        var input = new VehicleInput(
            row.Text("Plate number") ?? "", row.Needed("Brand") ?? "", row.Needed("Model") ?? "", row.Whole("Year") ?? 0,
            row.Text("Color"), VinOf(row), NotSavedYet, NotSavedYet, NotSavedYet, NotSavedYet,
            Choose(row, "Who owns it", Owners), Choose(row, "Status", VehicleStatuses), odometer, odometerDate, null);
        Check(row, input, new()
        {
            [nameof(input.PlateNumber)] = "Plate number", [nameof(input.Brand)] = "Brand", [nameof(input.Model)] = "Model",
            [nameof(input.Year)] = "Year", [nameof(input.Color)] = "Color", [nameof(input.Vin)] = "Chassis number (VIN)",
            [nameof(input.LatestOdometer)] = "Odometer (km)",
        });
        var documents = PlanDocuments(row);
        var (driver, remarks) = (row.Text("Main driver (employee number)"), row.Text("Driver remarks"));
        if (driver is not null) CheckDriver(row, driver, remarks, branch, input.Status, branchOf);

        if (company is null || type is null || branch is null || department is null) return;
        NewVehicles.Add(new PlannedVehicle(row, company, type, branch, department, input, documents, driver, remarks));
    }

    private List<VehicleDocumentInput> PlanDocuments(ImportRow row)
    {
        var (number, issued) = (row.Text("Sequence number"), row.Date("Istimara issue date"));
        var (insurer, policy) = (row.Text("Insurance company"), row.Text("Insurance policy number"));
        if (issued > _today) row.Refuse("Istimara issue date", ImportProblem.DateInFuture);

        var documents = new List<VehicleDocumentInput>();
        Add(VehicleDocumentType.Istimara, "Istimara expiry date", null, number, issued);
        Add(VehicleDocumentType.Fahas, "Fahas expiry date", null, null, null);
        Add(VehicleDocumentType.Insurance, "Insurance expiry date", insurer, policy, null);
        return documents;

        void Add(VehicleDocumentType type, string expiryHeading, string? provider, string? reference, DateOnly? issueDate)
        {
            var expiry = row.Date(expiryHeading);
            if (expiry is null)
            {
                // Without its last day the system cannot keep the document, and the rest would be lost silently.
                if ((provider ?? reference) is not null || issueDate is not null) row.Refuse(expiryHeading, ImportProblem.ExpiryNeeded);
                return;
            }

            if (expiry < issueDate) row.Refuse(expiryHeading, ImportProblem.EndBeforeStart);
            var input = new VehicleDocumentInput(type, null, provider, reference, issueDate, expiry, null, null);
            Check(row, input, new()
            {
                [nameof(input.Provider)] = "Insurance company",
                [nameof(input.Reference)] = type == VehicleDocumentType.Istimara ? "Sequence number" : "Insurance policy number",
            });
            documents.Add(input);
        }
    }

    private static void CheckDriver(
        ImportRow row, string driver, string? remarks, ImportChoice? branch, VehicleStatus status,
        Dictionary<string, ImportChoice?> branchOf)
    {
        const string heading = "Main driver (employee number)";
        if (!branchOf.TryGetValue(driver, out var driverBranch)) row.Refuse(heading, ImportProblem.UnknownEmployee);
        else if (status is VehicleStatus.Inactive or VehicleStatus.Disposed) row.Refuse(heading, ImportProblem.VehicleNotInUse);
        else if (remarks is null && branch is not null && driverBranch is not null && branch != driverBranch)
        {
            row.Refuse("Driver remarks", ImportProblem.OtherBranchReason); // Decision Q45.
        }
        else if (remarks is { Length: > 500 }) row.Refuse("Driver remarks", ImportProblem.WrongValue);
    }

    private static void CheckUnique(ImportRow row, string heading, string key, HashSet<string> known, HashSet<string> inFile)
    {
        if (key == "") row.Refuse(heading, ImportProblem.WrongValue);
        else if (known.Contains(key)) row.Refuse(heading, ImportProblem.AlreadyInSystem);
        else if (!inFile.Add(key)) row.Refuse(heading, ImportProblem.TwiceInFile);
    }

    private static string? VinOf(ImportRow row) => row.Text("Chassis number (VIN)")?.ToUpperInvariant();

    private static T Choose<T>(ImportRow row, string heading, Dictionary<string, T> choices) where T : struct
    {
        if (row.Needed(heading) is not { } text) return default;
        if (choices.TryGetValue(text, out var chosen)) return chosen;
        row.Refuse(heading, ImportProblem.NotInList);
        return default;
    }

    /// <summary>The same rules as for the form: the ones written on the input record.</summary>
    /// <param name="headings">The heading in the template for each field.</param>
    private static void Check<T>(ImportRow row, T input, Dictionary<string, string> headings)
    {
        foreach (var parameter in typeof(T).GetConstructors().Single(c => c.IsPublic).GetParameters())
        {
            if (!headings.TryGetValue(parameter.Name!, out var heading)) continue;
            var value = typeof(T).GetProperty(parameter.Name!)!.GetValue(input);
            var rules = parameter.GetCustomAttributes(typeof(ValidationAttribute), inherit: true).Cast<ValidationAttribute>();
            if (rules.Any(rule => !rule.IsValid(value))) row.Refuse(heading, ImportProblem.WrongValue);
        }
    }

    private ImportChoice? FindDepartment(ImportRow row, ImportChoice? branch)
    {
        if (row.Needed("Department") is not { } name || branch is null) return null;
        var named = _knownDepartments.Concat(_newDepartments).Where(d => d.IsActive && Same(d.Name, name)).ToList();
        var found = named.FirstOrDefault(d => d.Branch == branch) ?? named.FirstOrDefault(d => d.Branch is null)
            ?? AddDepartment(name, branch);
        if (found is null)
        {
            var elsewhere = named.Count > 0 || _file[Lists].Rows.Any(r => Same(r.Text("Department"), name));
            row.Refuse("Department", elsewhere ? ImportProblem.DepartmentNotInBranch : ImportProblem.NotInList);
        }

        return found;
    }

    private ImportChoice? AddLookup(string heading, string name) =>
        ListRow(heading, name) is { } row && Fits(row, heading, name, 100)
            ? new ImportChoice(row.Text(heading)!, 0) // As the list writes it.
            : null;

    private ImportChoice? AddBranch(string name) =>
        ListRow("Branch", name) is { } row && Fits(row, "Branch", name, 150)
            ? new ImportChoice(row.Text("Branch")!, 0) { Code = NewCode(row, "Branch code", _branchCodes) }
            : null;

    private ImportChoice? AddDepartment(string name, ImportChoice branch)
    {
        const string onlyFor = "Only for branch (empty = all)";
        var rows = _file[Lists].Rows.Where(r => Same(r.Text("Department"), name)).ToList();
        var row = rows.Find(r => Same(r.Text(onlyFor), branch.Name)) ?? rows.Find(r => r.Text(onlyFor) is null);
        if (row is null || !Fits(row, "Department", name, 150)) return null;

        var department = new ImportChoice(row.Text("Department")!, 0)
        {
            Code = NewCode(row, "Department code", _departmentCodes), Branch = row.Text(onlyFor) is null ? null : branch,
        };
        _newDepartments.Add(department);
        return department;
    }

    private ImportRow? ListRow(string heading, string name) => _file[Lists].Rows.FirstOrDefault(r => Same(r.Text(heading), name));

    private static bool Fits(ImportRow row, string heading, string name, int maxLength)
    {
        if (name.Length <= maxLength) return true;
        row.Refuse(heading, ImportProblem.WrongValue);
        return false;
    }

    private static string NewCode(ImportRow row, string heading, HashSet<string> used)
    {
        var code = row.Needed(heading) ?? "";
        if (code.Length > 20) row.Refuse(heading, ImportProblem.WrongValue);
        else if (code != "" && !used.Add(code)) row.Refuse(heading, ImportProblem.AlreadyInSystem);
        return code;
    }

    private static bool Same(string? one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<(string, ImportChoice)> Names(IEnumerable<KnownLookup> lookups) => lookups.SelectMany(l =>
    {
        var choice = new ImportChoice(l.NameEn, l.Id, l.IsActive);
        return Same(l.NameEn, l.NameAr) ? new[] { (l.NameEn, choice) } : [(l.NameEn, choice), (l.NameAr, choice)];
    });
}
