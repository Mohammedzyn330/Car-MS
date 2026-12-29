using System.Globalization;
using System.Text.RegularExpressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Imports;
using Fems.Application.Vehicles;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Fems.Infrastructure.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Imports;

/// <summary>
/// Adds and updates vehicles from the vehicle list of Tamm, as it is exported (decision Q63). It saves through the same
/// services as the screens, so the rules and the activity log are the same.
/// </summary>
public sealed partial class TammImportService(
    FemsDbContext db, IAccessService access, CompanyClock clock,
    IMasterDataService<VehicleInput, VehicleView> vehicles, IVehicleDocumentService documents) : ITammImportService
{
    private const string Plate = "Plate Number", PlateType = "Plate Type", Maker = "Vehicle Maker", Model = "Vehicle Model",
        Year = "Model Year", Sequence = "Sequence Number", Chassis = "Chassis Number", Color = "Major Color",
        Issued = "License issuance date", LicenseExpiry = "License Expiry Date", InspectionExpiry = "Inspection Expiry Date",
        DriverId = "Actual Driver Id";

    private const string PrivateCar = "Private Car";

    private static readonly string[] Needed =
        [Plate, PlateType, Maker, Model, Year, Sequence, Chassis, Color, Issued, LicenseExpiry, InspectionExpiry, DriverId];

    private static readonly Dictionary<string, string> Headings = new()
    {
        [nameof(VehicleInput.PlateNumber)] = Plate, [nameof(VehicleInput.Brand)] = Maker, [nameof(VehicleInput.Model)] = Model,
        [nameof(VehicleInput.Year)] = Year, [nameof(VehicleInput.Color)] = Color, [nameof(VehicleInput.Vin)] = Chassis,
        [nameof(VehicleInput.SequenceNumber)] = Sequence,
    };

    /// <param name="Documents">Only those that are newer than what the system has.</param>
    private sealed record Planned(
        ImportRow Row, Vehicle? Known, VehicleInput Input, string? DriverId, IReadOnlyList<VehicleDocumentInput> Documents)
    {
        public bool IsChange => Known is not null && (Documents.Count > 0 || FieldsChange || DriverId != Known.TammDriverId);

        public bool FieldsChange => Known is not null && Input != VehicleService.ToInput(Known) with { RowVersion = Input.RowVersion };
    }

    public async Task<TammImportResult> ImportAsync(
        Stream content, TammImportChoices choices, bool save, CancellationToken cancellationToken)
    {
        await access.EnsureEverythingAsync(
            [PermissionKeys.VehicleManage, PermissionKeys.VehicleDocumentsManage], cancellationToken);
        if (!await db.Set<Company>().AnyAsync(c => c.Id == choices.CompanyId && c.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "companyId");
        }

        var issues = new List<ImportIssue>();
        var sheet = await ImportSheet.ReadAsync(content, Needed, [], issues, cancellationToken);
        var known = await db.Set<Vehicle>().AsNoTracking().ToListAsync(cancellationToken);
        var expiries = await db.Set<VehicleDocument>()
            .Where(d => d.IsCurrent && (d.Type == VehicleDocumentType.Istimara || d.Type == VehicleDocumentType.Fahas))
            .ToDictionaryAsync(d => (d.VehicleId, d.Type), d => d.ExpiryDate, cancellationToken);

        var plan = PlanRows(sheet.Rows, known, expiries, choices);
        var found = plan.Select(p => p.Known?.Id).ToHashSet();
        string[] missing =
        [
            .. known.Where(v => v.CompanyId == choices.CompanyId && !found.Contains(v.Id)
                    && v.Status is not (VehicleStatus.Inactive or VehicleStatus.Disposed))
                .Select(v => v.PlateNumber),
        ];

        var added = plan.Count(p => p.Known is null);
        if (save && issues.Count == 0 && added > 0
            && choices is not { BranchId: not null, DepartmentId: not null, CarTypeId: not null, OtherTypeId: not null })
        {
            throw new RuleException(RuleCodes.ImportChoicesNeeded);
        }

        var saved = save && issues.Count == 0 && await db.SaveAllAsync(async () =>
        {
            foreach (var vehicle in plan.Where(p => p.Known is null || p.IsChange))
            {
                await db.SaveRowAsync(vehicle.Row, Plate, () => SaveVehicleAsync(vehicle, cancellationToken));
            }
        }, cancellationToken);
        return new TammImportResult(
            saved, ExpectedNumber(sheet.Above), sheet.Rows.Count, added, plan.Count(p => p.IsChange),
            plan.Count(p => p.Known is not null && !p.IsChange), plan.Sum(p => p.Documents.Count), missing, issues);
    }

    private List<Planned> PlanRows(
        IReadOnlyList<ImportRow> rows, List<Vehicle> known, Dictionary<(long, VehicleDocumentType), DateOnly> expiries,
        TammImportChoices choices)
    {
        var bySequence = known.Where(v => v.SequenceNumber is not null).ToDictionary(v => v.SequenceNumber!);
        var byVin = known.Where(v => v.Vin is not null).ToDictionary(v => v.Vin!, StringComparer.OrdinalIgnoreCase);
        var byPlate = known.Where(v => v.Status != VehicleStatus.Disposed).ToDictionary(v => v.PlateKey);
        var (sequences, vins, plates) = (new HashSet<string>(), new HashSet<string>(), new HashSet<string>());

        var plan = new List<Planned>();
        foreach (var row in rows)
        {
            var (plate, sequence, vin) = (row.Needed(Plate), row.Needed(Sequence), row.Needed(Chassis)?.ToUpperInvariant());
            var key = plate is null ? null : Vehicle.ToPlateKey(plate);
            if (key == "") row.Refuse(Plate, ImportProblem.WrongValue);
            row.CheckOnce(Plate, key, plates);
            row.CheckOnce(Sequence, sequence, sequences);
            row.CheckOnce(Chassis, vin, vins);

            // The plate can change, so it only finds a vehicle that was typed in without the other two numbers.
            var (sameSequence, sameVin) = (Find(bySequence, sequence), Find(byVin, vin));
            var vehicle = sameSequence ?? sameVin;
            if (vehicle is null && Find(byPlate, key) is { SequenceNumber: null, Vin: null } samePlate) vehicle = samePlate;
            if (sameSequence is not null && sameVin is not null && sameSequence.Id != sameVin.Id)
            {
                row.Refuse(Chassis, ImportProblem.DifferentVehicles);
            }

            if (vehicle?.CompanyId is { } company && company != choices.CompanyId) row.Refuse(Plate, ImportProblem.OtherCompany);
            plan.Add(PlanRow(row, vehicle, plate, sequence, vin, expiries, choices));
        }

        return plan;

        static Vehicle? Find(Dictionary<string, Vehicle> vehicles, string? key) =>
            key is null ? null : vehicles.GetValueOrDefault(key);
    }

    private Planned PlanRow(
        ImportRow row, Vehicle? known, string? plate, string? sequence, string? vin,
        Dictionary<(long, VehicleDocumentType), DateOnly> expiries, TammImportChoices choices)
    {
        // For a new vehicle. A missing choice is refused before anything is saved.
        var typeId = string.Equals(row.Needed(PlateType), PrivateCar, StringComparison.OrdinalIgnoreCase)
            ? choices.CarTypeId : choices.OtherTypeId;
        var start = known is not null
            ? VehicleService.ToInput(known)
            : new VehicleInput(
                "", "", "", 0, null, null, null, typeId ?? 0, choices.CompanyId, choices.BranchId ?? 0, choices.DepartmentId ?? 0,
                OwnershipType.Company, VehicleStatus.Active, null, null, null);
        var input = start with
        {
            PlateNumber = plate ?? "", Brand = row.Needed(Maker) ?? "", Model = row.Needed(Model) ?? "",
            Year = row.Whole(Year) ?? 0, Color = row.Text(Color) ?? start.Color, Vin = vin, SequenceNumber = sequence,
            CompanyId = choices.CompanyId,
        };
        row.Check(input, Headings);

        var newer = new List<VehicleDocumentInput>();
        var issued = row.Date(Issued);
        if (issued > clock.Today) row.Refuse(Issued, ImportProblem.DateInFuture);
        AddWhenNewer(VehicleDocumentType.Istimara, LicenseExpiry, sequence, issued);
        AddWhenNewer(VehicleDocumentType.Fahas, InspectionExpiry, null, null);
        return new Planned(row, known, input, row.Text(DriverId), newer);

        void AddWhenNewer(VehicleDocumentType type, string heading, string? reference, DateOnly? issueDate)
        {
            if (row.Date(heading) is not { } expiry) return;
            if (expiry < issueDate) row.Refuse(heading, ImportProblem.EndBeforeStart);
            if (known is not null && expiries.TryGetValue((known.Id, type), out var current) && current >= expiry) return;
            newer.Add(new VehicleDocumentInput(type, null, null, reference, issueDate, expiry, null, null));
        }
    }

    private async Task SaveVehicleAsync(Planned planned, CancellationToken cancellationToken)
    {
        var id = planned.Known?.Id ?? 0;
        if (planned.Known is null) id = (await vehicles.CreateAsync(planned.Input, cancellationToken)).Id;
        else if (planned.FieldsChange) await vehicles.UpdateAsync(id, planned.Input, cancellationToken);

        if (planned.DriverId != planned.Known?.TammDriverId)
        {
            var vehicle = await db.Set<Vehicle>().SingleAsync(v => v.Id == id, cancellationToken);
            vehicle.TammDriverId = planned.DriverId is { Length: <= 20 } driver ? driver : null;
            await db.SaveOrExplainAsync(cancellationToken);
        }

        foreach (var document in planned.Documents) await documents.AddAsync(id, document, cancellationToken);
    }

    /// <summary>From the line "Number of vehicles  48" above the headings.</summary>
    private static int? ExpectedNumber(IReadOnlyList<string> above) =>
        above.Select(text => NumberOfVehicles().Match(text)).FirstOrDefault(m => m.Success) is { } match
            ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"^\s*Number of vehicles\s*:?\s*([0-9]{1,6})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex NumberOfVehicles();
}
