using System.Net;
using System.Text;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>The import of vehicles from the Excel template, through the API (task 1.11).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class VehicleImportTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private static readonly string[] Everything =
    [
        PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign, PermissionKeys.VehicleDocumentsManage,
        PermissionKeys.AdminMastersManage,
    ];

    /// <summary>Names no other test uses.</summary>
    private readonly string _code = SharedApi.NewCode()[..8];

    private string Branch => $"Branch {_code}";

    private string OtherBranch => $"Other {_code}";

    private string Department => $"Department {_code}";

    private DateOnly Today => DateOnly.FromDateTime(shared.Clock.GetUtcNow().UtcDateTime.AddHours(3)); // Riyadh

    [Fact]
    public async Task Check_SaysWhatWouldBeAdded_AndSavesNothing()
    {
        var result = await ImportAsync(File(), save: false);

        Problems(result).Should().BeEmpty();
        result.GetProperty("saved").GetBoolean().Should().BeFalse();
        Numbers(result).Should().Be((2, 1, 3, 2, 0));
        Texts(result, "newCompanies").Should().Equal($"Company {_code}");
        Texts(result, "newVehicleTypes").Should().BeEmpty("Car is in the system already");
        Texts(result, "newBranches").Should().Equal(Branch, OtherBranch);
        Texts(result, "newDepartments").Should().Equal(Department);
        await using var db = database.CreateContext();
        (await db.Set<Branch>().AnyAsync(b => b.Name == Branch)).Should().BeFalse();
        (await db.Set<Vehicle>().AnyAsync(v => v.PlateNumber.Contains(_code))).Should().BeFalse();
    }

    [Fact]
    public async Task Import_SavesVehiclesDriversAndDocuments_WithTheActivityLog()
    {
        var result = await ImportAsync(File(), save: true);

        Problems(result).Should().BeEmpty();
        result.GetProperty("saved").GetBoolean().Should().BeTrue();
        await using var db = database.CreateContext();
        var vehicle = await db.Set<Vehicle>().Include(v => v.Company).Include(v => v.Branch).Include(v => v.Department)
            .SingleAsync(v => v.PlateNumber == $"أ ب {_code} 1");
        vehicle.Company!.NameEn.Should().Be($"Company {_code}");
        vehicle.Branch!.Code.Should().Be($"B1{_code}");
        vehicle.Department!.BranchId.Should().BeNull("the list has it for all branches");
        (vehicle.Year, vehicle.Vin, vehicle.Status, vehicle.Ownership, vehicle.LatestOdometer, vehicle.LatestOdometerDate).Should()
            .Be((2022, $"VIN{_code}1".ToUpperInvariant(), VehicleStatus.Active, OwnershipType.Leased, 85000, new DateOnly(2026, 6, 20)));

        var documents = await db.Set<VehicleDocument>().Where(d => d.VehicleId == vehicle.Id).OrderBy(d => d.ExpiryDate).ToListAsync();
        documents.Select(d => (d.Type, d.Reference, d.IssueDate, d.ExpiryDate)).Should().Equal(
            (VehicleDocumentType.Fahas, null, null, new DateOnly(2026, 6, 30)),
            (VehicleDocumentType.Insurance, "POL-1", null, new DateOnly(2027, 3, 31)),
            (VehicleDocumentType.Istimara, "500000001", new DateOnly(2012, 9, 17), new DateOnly(2027, 4, 8)));

        var driver = await db.Set<VehicleAssignment>().Include(a => a.Employee).SingleAsync(a => a.VehicleId == vehicle.Id);
        (driver.IsPrimary, driver.ValidFrom, driver.ValidTo, driver.Employee!.EmployeeNo, driver.Employee.Mobile).Should()
            .Be((true, Today, null, $"1{_code}", "0500000001"));
        (await db.Set<Employee>().Where(e => e.Id == driver.EmployeeId).Select(e => e.ReportingManager!.EmployeeNo).SingleAsync())
            .Should().Be($"2{_code}", "the manager stands below the driver in the file");
        (await db.Set<AuditLog>().AnyAsync(a => a.EntityType == nameof(Vehicle) && a.EntityId == vehicle.Id)).Should().BeTrue();

        // The same file again: the people are known, the vehicles are refused and not changed.
        var again = await ImportAsync(File(), save: true);
        again.GetProperty("saved").GetBoolean().Should().BeFalse();
        again.GetProperty("knownEmployees").GetInt32().Should().Be(2);
        Problems(again).Should().BeEquivalentTo(
            "Vehicles 2 Plate number AlreadyInSystem", "Vehicles 2 Chassis number (VIN) AlreadyInSystem",
            "Vehicles 3 Plate number AlreadyInSystem");
        (await db.Set<Branch>().CountAsync(b => b.Name == Branch)).Should().Be(1);
    }

    public static TheoryData<string, object?, string> Mistakes => new()
    {
        { "Plate number", null, "Plate number Required" },
        { "Plate number", "--", "Plate number WrongValue" },
        { "Plate number", "TWICE", "Plate number TwiceInFile" },
        { "Plate number", new string('1', 21), "Plate number WrongValue" },
        { "Company", null, "Company Required" },
        { "Company", "Nobody", "Company NotInList" },
        { "Vehicle type", "Boat", "Vehicle type NotInList" },
        { "Branch", "Mars", "Branch NotInList" },
        { "Department", "Nobody", "Department NotInList" },
        { "Department", "ELSEWHERE", "Department DepartmentNotInBranch" },
        { "Year", 1900, "Year WrongValue" },
        { "Year", "new", "Year WrongValue" },
        { "Brand", VehicleImportFile.ExcelError, "Brand ExcelError" },
        { "Color", new string('x', 31), "Color WrongValue" },
        { "Chassis number (VIN)", "AB-1234567", "Chassis number (VIN) WrongValue" },
        { "Who owns it", "Me", "Who owns it NotInList" },
        { "Status", "Flying", "Status NotInList" },
        { "Status", "Inactive", "Main driver (employee number) VehicleNotInUse" },
        { "Odometer date", null, "Odometer date OdometerIncomplete" },
        { "Odometer (km)", null, "Odometer (km) OdometerIncomplete" },
        { "Odometer (km)", -5, "Odometer (km) WrongValue" },
        { "Odometer date", "2999-01-01", "Odometer date DateInFuture" },
        { "Istimara expiry date", "1448-02-31", "Istimara expiry date WrongDate" },
        { "Istimara expiry date", null, "Istimara expiry date ExpiryNeeded" },
        { "Istimara expiry date", "1430-01-01", "Istimara expiry date EndBeforeStart" },
        { "Insurance expiry date", "-", "Insurance expiry date ExpiryNeeded" },
        { "Main driver (employee number)", "77777", "Main driver (employee number) UnknownEmployee" },
        { "Branch", "OTHER", "Driver remarks OtherBranchReason" },
    };

    [Theory]
    [MemberData(nameof(Mistakes))]
    public async Task OneMistake_IsNamed_AndNothingIsSaved(string heading, object? value, string expected)
    {
        var file = File();
        file.Vehicles[0][heading] = value switch
        {
            "TWICE" => $" اب-{_code}2 ".Replace("اب", "أب"), "OTHER" => OtherBranch, "ELSEWHERE" => $"Elsewhere {_code}", _ => value,
        };

        var result = await ImportAsync(file, save: true);

        Problems(result).Should().ContainSingle().Which.Should().BeOneOf($"Vehicles 2 {expected}", $"Vehicles 3 {expected}");
        result.GetProperty("saved").GetBoolean().Should().BeFalse();
        await using var db = database.CreateContext();
        (await db.Set<Branch>().AnyAsync(b => b.Name == Branch)).Should().BeFalse("one mistake stops everything");
    }

    [Fact]
    public async Task MistakesInEmployeesAndLists_AreNamed()
    {
        var file = File();
        file.Employees[0]["Mobile"] = "12";
        file.Employees[0]["Reports to (employee number)"] = "nobody";
        file.Employees[1]["Name"] = " ";
        file.Employees[1]["Reports to (employee number)"] = $"2{_code}";
        file.Employees.Add(new(file.Employees[1]));
        file.Lists[0]["Branch code"] = null;

        Problems(await ImportAsync(file, save: true)).Should().BeEquivalentTo(
            "Employees 2 Mobile WrongValue", "Employees 2 Reports to (employee number) UnknownEmployee",
            "Employees 3 Name Required", "Employees 3 Reports to (employee number) WrongValue",
            "Employees 4 Employee number TwiceInFile", "Employees 4 Reports to (employee number) WrongValue",
            "Lists 4 Branch code Required");
    }

    [Fact]
    public async Task DriverWhoIsInTheSystem_NeedsNoRowInTheFile_UnlessTheyLeft()
    {
        (await ImportAsync(File(), save: true)).GetProperty("saved").GetBoolean().Should().BeTrue();
        var file = File();
        file.Employees.Clear();
        file.Vehicles.RemoveAt(1);
        file.Vehicles[0]["Plate number"] = $"{_code} 9";
        file.Vehicles[0]["Chassis number (VIN)"] = null;
        file.Vehicles[0]["Main driver (employee number)"] = $"2{_code}";
        Problems(await ImportAsync(file, save: false)).Should().Equal("Vehicles 2 Driver remarks OtherBranchReason");

        file.Vehicles[0]["Driver remarks"] = "Works here this month";
        (await ImportAsync(file, save: true)).GetProperty("saved").GetBoolean().Should().BeTrue();

        await using var db = database.CreateContext();
        await db.Set<Employee>().Where(e => e.EmployeeNo == $"2{_code}")
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.EmploymentStatus, EmploymentStatus.Left));
        file.Vehicles[0]["Plate number"] = $"{_code} 10";
        Problems(await ImportAsync(file, save: true)).Should().Equal("Vehicles 2 Main driver (employee number) UnknownEmployee");
    }

    [Fact]
    public async Task WithoutEveryPermissionForAllData_NothingCanBeImported()
    {
        (await PostAsync(shared.CreateClient(), File().ToContent())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        foreach (var missing in Everything)
        {
            var client = (await shared.SignInWithUserAsync(
                [.. Everything.Where(p => p != missing)], ScopeType.All, null, SharedApi.LongAgo)).Client;
            (await PostAsync(client, File().ToContent())).StatusCode.Should().Be(HttpStatusCode.Forbidden, missing);
        }

        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Mine" };
        db.Add(branch);
        await db.SaveChangesAsync();
        var branchAdmin = (await shared.SignInWithUserAsync(Everything, ScopeType.Branch, branch.Id, SharedApi.LongAgo)).Client;
        (await PostAsync(branchAdmin, File().ToContent())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AnotherFile_IsRefused_AndTheEmptyTemplateHasNothingToImport()
    {
        var admin = await SignInAsync();
        var template = await System.IO.File.ReadAllBytesAsync(TemplatePath());
        (await CodeAsync(VehicleImportFile.ToContent(template))).Should().Be("import_empty", "its headings are the right ones");
        (await CodeAsync(VehicleImportFile.ToContent(Encoding.UTF8.GetBytes("plate;brand")))).Should().Be("import_template");
        var renamed = File();
        renamed.VehicleHeadings[1] = "Number plate";
        (await CodeAsync(renamed.ToContent())).Should().Be("import_template");

        async Task<string?> CodeAsync(MultipartFormDataContent content)
        {
            using var response = await PostAsync(admin, content);
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();
        }
    }

    /// <summary>Two vehicles, a driver and their manager. Dates as in the export of Absher, as text and as numbers of Excel.</summary>
    private VehicleImportFile File()
    {
        var file = new VehicleImportFile();
        file.Lists.Add(new()
        {
            ["Company"] = $"Company {_code}", ["Branch"] = Branch, ["Branch code"] = $"B1{_code}",
            ["Department"] = Department, ["Department code"] = $"D1{_code}", ["Vehicle type"] = "Car",
        });
        file.Lists.Add(new()
        {
            ["Branch"] = OtherBranch, ["Branch code"] = $"B2{_code}", ["Department"] = $"Elsewhere {_code}",
            ["Department code"] = $"D2{_code}", ["Only for branch (empty = all)"] = OtherBranch,
        });
        file.Employees.Add(new()
        {
            ["Employee number"] = $"1{_code}", ["Name"] = "Test Driver", ["Mobile"] = 500000001, ["Branch"] = Branch,
            ["Department"] = Department, ["Job title"] = "Driver", ["Status"] = "Working",
            ["Reports to (employee number)"] = $"2{_code}",
        });
        file.Employees.Add(new()
        {
            ["Employee number"] = $"2{_code}", ["Name"] = "Test Manager", ["Mobile"] = "0500000002", ["Branch"] = OtherBranch,
            ["Department"] = Department, ["Job title"] = "Manager", ["Status"] = "on leave",
        });
        file.Vehicles.Add(new()
        {
            ["Check"] = "OK", ["Plate number"] = $"أ ب {_code} 1", ["Company"] = $"company {_code}", ["Vehicle type"] = "Car",
            ["Brand"] = "تويوتا", ["Model"] = "Hiace", ["Year"] = 2022, ["Color"] = "White",
            ["Chassis number (VIN)"] = $"vin{_code}1", ["Sequence number"] = 500000001, ["Branch"] = Branch,
            ["Department"] = Department, ["Who owns it"] = "Leased", ["Status"] = "In use", ["Odometer (km)"] = 85000,
            ["Odometer date"] = "2026-06-20", ["Istimara issue date"] = "1433-11-01", ["Istimara expiry date"] = "1448-11-01",
            ["Fahas expiry date"] = "1448/01/15", ["Insurance company"] = "Test Insurer", ["Insurance policy number"] = "POL-1",
            ["Insurance expiry date"] = 46477, ["Main driver (employee number)"] = $"1{_code}",
        });
        file.Vehicles.Add(new()
        {
            ["Plate number"] = $"أ ب {_code} 2", ["Company"] = $"Company {_code}", ["Vehicle type"] = "Car", ["Brand"] = "Isuzu",
            ["Model"] = "NPR", ["Year"] = "2012", ["Branch"] = Branch, ["Department"] = Department,
            ["Who owns it"] = "The company", ["Status"] = "Inactive", ["Fahas expiry date"] = "-",
        });
        return file;
    }

    private async Task<HttpClient> SignInAsync() =>
        (await shared.SignInWithUserAsync(Everything, ScopeType.All, null, SharedApi.LongAgo)).Client;

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, HttpContent content, bool save = false) =>
        client.PostAsync($"/api/vehicles/import?save={(save ? "true" : "false")}", content);

    private async Task<JsonElement> ImportAsync(VehicleImportFile file, bool save)
    {
        using var response = await PostAsync(await SignInAsync(), file.ToContent(), save);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement;
    }

    private static string[] Problems(JsonElement result) =>
    [
        .. result.GetProperty("issues").EnumerateArray().Select(i =>
            $"{i.GetProperty("sheet")} {i.GetProperty("row")} {i.GetProperty("column")} {i.GetProperty("problem")}"),
    ];

    private static (int, int, int, int, int) Numbers(JsonElement result) => (
        result.GetProperty("vehicles").GetInt32(), result.GetProperty("drivers").GetInt32(),
        result.GetProperty("documents").GetInt32(), result.GetProperty("newEmployees").GetInt32(),
        result.GetProperty("knownEmployees").GetInt32());

    private static string?[] Texts(JsonElement result, string property) =>
        [.. result.GetProperty(property).EnumerateArray().Select(t => t.GetString())];

    private static string TemplatePath()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "frontend", "public", "templates", "vehicle-import.xlsx");
            if (System.IO.File.Exists(path)) return path;
        }

        throw new FileNotFoundException("The template of the import is missing.");
    }
}
