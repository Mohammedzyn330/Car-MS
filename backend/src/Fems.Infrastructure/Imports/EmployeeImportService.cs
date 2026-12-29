using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Imports;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Imports;

/// <summary>
/// Adds and updates employees from the list of HR (decision Q63). It saves through the same services as the screens, so
/// the rules and the activity log are the same.
/// </summary>
public sealed class EmployeeImportService(
    FemsDbContext db, IAccessService access,
    IMasterDataService<CompanyInput, CompanyView> companies,
    IMasterDataService<BranchInput, BranchView> branches,
    IMasterDataService<DepartmentInput, DepartmentView> departments,
    IMasterDataService<EmployeeInput, EmployeeView> employees) : IEmployeeImportService
{
    private const string EmployeeNo = "Employee No", NationalId = "Iqama No", FirstName = "First Name", LastName = "Last Name",
        FirstNameAr = "First Name Ar", LastNameAr = "Last Name Ar", Email = "Email", Phone = "Phone", CompanyName = "Company",
        BranchName = "Branch", DepartmentName = "Department", Position = "Position", Status = "Employment Status";

    private static readonly string[] Needed =
        [NationalId, FirstName, LastName, Phone, CompanyName, BranchName, DepartmentName, Position];

    private static readonly string[] Optional = [EmployeeNo, FirstNameAr, LastNameAr, Email, Status];

    private static readonly Dictionary<string, EmploymentStatus> Statuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["active"] = EmploymentStatus.Active, ["on leave"] = EmploymentStatus.OnLeave,
        ["inactive"] = EmploymentStatus.Left, ["left"] = EmploymentStatus.Left,
    };

    private static readonly Dictionary<string, string> Headings = new()
    {
        [nameof(EmployeeInput.EmployeeNo)] = EmployeeNo, [nameof(EmployeeInput.Name)] = FirstName,
        [nameof(EmployeeInput.NameAr)] = FirstNameAr, [nameof(EmployeeInput.NationalId)] = NationalId,
        [nameof(EmployeeInput.JobTitle)] = Position, [nameof(EmployeeInput.Mobile)] = Phone, [nameof(EmployeeInput.Email)] = Email,
    };

    /// <summary>A company, branch or department that rows name.</summary>
    private sealed class Place(string name, long id, bool isActive = true)
    {
        public string Name => name;

        public bool IsActive => isActive;

        /// <summary>0 until it is saved.</summary>
        public long Id { get; set; } = id;
    }

    private sealed record Planned(ImportRow Row, Employee? Known, EmployeeInput Input, Place Company, Place Branch, Place Department)
    {
        public bool IsChange => Known is not null && (
            Company.Id != Known.CompanyId || Branch.Id != Known.BranchId || Department.Id != Known.DepartmentId
            || Input.NationalId != Known.NationalId || Input.Name != Known.Name || Input.NameAr != Known.NameAr
            || Input.JobTitle != Known.JobTitle || Input.Mobile != Known.Mobile || Input.Email != Known.Email
            || Input.EmploymentStatus != Known.EmploymentStatus);
    }

    /// <summary>The places by name. A name that the system does not have is added.</summary>
    private sealed class Places(IEnumerable<(string Name, Place Place)> known)
    {
        private readonly ILookup<string, Place> _known = known.ToLookup(k => k.Name, k => k.Place, StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Place> _added = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyCollection<Place> Added => _added.Values;

        public IReadOnlyList<string> AddedNames => [.. _added.Values.Select(p => p.Name)];

        public Place? Find(ImportRow row, string heading, int maxLength)
        {
            if (row.Needed(heading) is not { } name) return null;
            if (_known[name].FirstOrDefault(p => p.IsActive) is { } found) return found;
            if (_known.Contains(name) || name.Length > maxLength)
            {
                row.Refuse(heading, name.Length > maxLength ? ImportProblem.WrongValue : ImportProblem.NotActive);
                return null;
            }

            if (!_added.TryGetValue(name, out var added)) _added[name] = added = new Place(name, 0);
            return added;
        }
    }

    public async Task<EmployeeImportResult> ImportAsync(Stream content, bool save, CancellationToken cancellationToken)
    {
        // The list can name any branch, and can add companies.
        await access.EnsureEverythingAsync(
            [PermissionKeys.AdminMastersManage, PermissionKeys.VehicleManage], cancellationToken);

        var issues = new List<ImportIssue>();
        var sheet = await ImportSheet.ReadAsync(content, Needed, Optional, issues, cancellationToken);
        var companyPlaces = new Places((await db.Set<Company>().OrderBy(c => c.Id).AsNoTracking().ToListAsync(cancellationToken))
            .SelectMany(c =>
            {
                var place = new Place(c.NameEn, c.Id, c.IsActive);
                return new[] { (c.NameEn, place), (c.NameAr, place) };
            }));
        var knownBranches = await db.Set<Branch>().OrderBy(b => b.Id).AsNoTracking().ToListAsync(cancellationToken);
        var branchPlaces = new Places(knownBranches.Select(b => (b.Name, new Place(b.Name, b.Id, b.IsActive))));
        var knownDepartments = await db.Set<Department>().OrderBy(d => d.Id).AsNoTracking().ToListAsync(cancellationToken);
        // A new department works for all branches, as the list has the same ones everywhere.
        var departmentPlaces = new Places(
            knownDepartments.Where(d => d.BranchId is null).Select(d => (d.Name, new Place(d.Name, d.Id, d.IsActive))));
        var ofBranch = knownDepartments.Where(d => d.BranchId is not null && d.IsActive)
            .ToLookup(d => (d.BranchId!.Value, d.Name.ToUpperInvariant()), d => new Place(d.Name, d.Id));

        var plan = new List<Planned>();
        var (byId, byNumber) = await FindKnownAsync(sheet.Rows, cancellationToken);
        var (idsInFile, numbersInFile) = (new HashSet<string>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        foreach (var row in sheet.Rows)
        {
            var (id, number) = (row.Needed(NationalId), row.Text(EmployeeNo));
            row.CheckOnce(NationalId, id, idsInFile);
            row.CheckOnce(EmployeeNo, number, numbersInFile);
            var known = id is null ? null : byId.GetValueOrDefault(id);
            var holder = number is null ? null : byNumber.GetValueOrDefault(number);
            if (number is not null && (known is null ? holder?.NationalId is not null : known.Id != holder?.Id))
            {
                row.Refuse(EmployeeNo, ImportProblem.OtherEmployeeNo);
            }

            known ??= holder;
            var input = ToInput(row, id, number, known);
            row.Check(input, Headings);
            var company = companyPlaces.Find(row, CompanyName, 100);
            var branch = branchPlaces.Find(row, BranchName, 150);
            var department = branch is { Id: > 0 } && row.Text(DepartmentName) is { } name
                ? ofBranch[(branch.Id, name.ToUpperInvariant())].FirstOrDefault() : null;
            department ??= departmentPlaces.Find(row, DepartmentName, 150);
            if (company is null || branch is null || department is null) continue;
            plan.Add(new Planned(row, known, input, company, branch, department));
        }

        var changes = plan.Where(p => p.Known is null || p.IsChange).ToList();
        var (added, changed) = (changes.Count(p => p.Known is null), changes.Count(p => p.Known is not null));
        var saved = save && issues.Count == 0 && await db.SaveAllAsync(SaveAsync, cancellationToken);
        return new EmployeeImportResult(
            saved, added, changed, plan.Count - changes.Count, companyPlaces.AddedNames, branchPlaces.AddedNames,
            departmentPlaces.AddedNames, issues);

        async Task SaveAsync()
        {
            // The list has one name for these. The admin can add the other language later.
            foreach (var company in companyPlaces.Added)
            {
                company.Id = (await companies.CreateAsync(new(company.Name, company.Name, null, true, null), cancellationToken)).Id;
            }

            var branchCodes = NewCodes("BR", knownBranches.Select(b => b.Code));
            foreach (var branch in branchPlaces.Added)
            {
                var input = new BranchInput(branchCodes(), branch.Name, null, null, null, null, true, null);
                branch.Id = (await branches.CreateAsync(input, cancellationToken)).Id;
            }

            var departmentCodes = NewCodes("DEP", knownDepartments.Select(d => d.Code));
            foreach (var department in departmentPlaces.Added)
            {
                var input = new DepartmentInput(departmentCodes(), department.Name, null, null, true, null);
                department.Id = (await departments.CreateAsync(input, cancellationToken)).Id;
            }

            foreach (var (row, known, planned, company, branch, department) in changes)
            {
                var input = planned with { CompanyId = company.Id, BranchId = branch.Id, DepartmentId = department.Id };
                await db.SaveRowAsync(row, NationalId, () => known is null
                    ? employees.CreateAsync(input, cancellationToken)
                    : employees.UpdateAsync(known.Id, input, cancellationToken));
            }
        }
    }

    private async Task<(Dictionary<string, Employee> ById, Dictionary<string, Employee> ByNumber)> FindKnownAsync(
        IReadOnlyList<ImportRow> rows, CancellationToken cancellationToken)
    {
        string[] ids = [.. rows.Select(r => r.Text(NationalId)).OfType<string>().Distinct()];
        string[] numbers = [.. rows.Select(r => r.Text(EmployeeNo)).OfType<string>().Distinct()];
        var known = await db.Set<Employee>().AsNoTracking()
            .Where(e => ids.Contains(e.NationalId) || numbers.Contains(e.EmployeeNo)).ToListAsync(cancellationToken);
        return (
            known.Where(e => e.NationalId is not null).ToDictionary(e => e.NationalId!),
            known.ToDictionary(e => e.EmployeeNo, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>An optional cell that is empty changes nothing about an employee who is known.</summary>
    private static EmployeeInput ToInput(ImportRow row, string? id, string? number, Employee? known)
    {
        var status = known?.EmploymentStatus ?? EmploymentStatus.Active;
        if (row.Text(Status) is { } text)
        {
            if (!Statuses.TryGetValue(text, out var listed)) row.Refuse(Status, ImportProblem.WrongValue);
            // An old list may still have someone who left. Only a person brings them back.
            else if (status != EmploymentStatus.Left) status = listed;
        }

        return new EmployeeInput(
            known?.EmployeeNo ?? number, Join(row.Needed(FirstName), row.Needed(LastName)) ?? "",
            Join(row.Text(FirstNameAr), row.Text(LastNameAr)) ?? known?.NameAr, id, null, 0, 0, row.Needed(Position) ?? "",
            ToMobile(row.Needed(Phone)) ?? "", row.Text(Email) ?? known?.Email, status, known?.ReportingManagerId,
            known?.WhatsAppOptIn ?? false, known?.RowVersion);
    }

    /// <summary>One space between the words, also where the list has more.</summary>
    private static string? Join(string? first, string? last)
    {
        var name = string.Join(' ', $"{first} {last}".Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return name == "" ? null : name;
    }

    /// <summary>The list writes a Saudi mobile as 9665…, +9665…, 05… or 5…; the system keeps 05….</summary>
    private static string? ToMobile(string? phone)
    {
        if (phone is null) return null;
        var digits = string.Concat(phone.Where(char.IsAsciiDigit)).TrimStart('0');
        if (digits.StartsWith("966", StringComparison.Ordinal)) digits = digits[3..].TrimStart('0');
        return digits.Length == 9 && digits[0] == '5' ? "0" + digits : phone;
    }

    private static Func<string> NewCodes(string prefix, IEnumerable<string> used)
    {
        var (taken, number) = (used.ToHashSet(StringComparer.OrdinalIgnoreCase), 0);
        return () =>
        {
            string code;
            do code = $"{prefix}-{++number:000}";
            while (!taken.Add(code));
            return code;
        };
    }
}
