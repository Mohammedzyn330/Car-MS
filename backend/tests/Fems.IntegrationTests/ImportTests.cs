using System.Globalization;
using System.Net;
using System.Net.Http.Json;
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

/// <summary>The employee list, the Tamm file and the page that links them, through the API (task 1.12).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class ImportTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string EmployeePath = "/api/employees/import", TammPath = "/api/vehicles/import";

    private static readonly string[] Everything =
    [
        PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign, PermissionKeys.VehicleDocumentsManage,
        PermissionKeys.AdminMastersManage,
    ];

    private static readonly string[] EmployeeHeadings =
    [
        "Employee No", "Iqama No", "First Name", "Last Name", "First Name Ar", "Last Name Ar", "Email", "Phone", "Gender",
        "Nationality", "Company", "Branch", "Department", "Position", "Employment Status",
    ];

    /// <summary>As Tamm writes them, also the double one.</summary>
    private static readonly string[] TammHeadings =
    [
        "", "Plate Number", "Plate Type", "Vehicle Maker", "Vehicle Model", "Model Year", "Sequence Number", "Chassis Number",
        "Major Color", "vehicle Status", "Vehicle ownership date", "License Expiry Date", "Inspection Expiry Date",
        "Actual Driver Id", "Actual Driver Name", "MVPI Status", "Insurance Status", "Restriction Status",
        "License issuance date", "Vehicle Status", "Body Type",
    ];

    /// <summary>Names and numbers no other test uses.</summary>
    private readonly string _code = SharedApi.NewCode()[..8];

    private readonly string _digits = Random.Shared.Next(1_000_000, 9_999_999).ToString(CultureInfo.InvariantCulture);

    private string Company => $"Company {_code}";

    private string Id(int number) => $"2{_digits}{number:00}";

    [Fact]
    public async Task EmployeeList_IsCheckedFirst_ThenSavedWithPermanentCodes()
    {
        var admin = await SignInAsync();
        var check = await EmployeesAsync(admin, People(), save: false);
        Issues(check).Should().BeEmpty();
        Counts(check).Should().Be((2, 0, 0));
        Texts(check, "newCompanies").Should().Equal(Company);
        Texts(check, "newBranches").Should().Equal($"{Company} - Riyadh", $"{Company} - Tabuk");
        Texts(check, "newDepartments").Should().Equal($"Sales {_code}");
        await using var db = database.CreateContext();
        (await db.Set<Employee>().AnyAsync(e => e.NationalId == Id(1))).Should().BeFalse("it was only a check");

        (await EmployeesAsync(admin, People(), save: true)).GetProperty("saved").GetBoolean().Should().BeTrue();
        var first = await PersonAsync(1);
        first.EmployeeNo.Should().MatchRegex("^EMP-[0-9]{4,}$");
        (first.Name, first.NameAr, first.Mobile, first.JobTitle, first.EmploymentStatus).Should()
            .Be(("Test Driver", "سائق تجربة", "0500000001", "Driver", EmploymentStatus.Active));
        (first.Company!.NameEn, first.Branch!.Name, first.Department!.BranchId).Should().Be((Company, $"{Company} - Riyadh", null));
        var second = await PersonAsync(2);
        second.Mobile.Should().Be("0500000002", "the list has it without the first 0");
        second.EmployeeNo.Should().NotBe(first.EmployeeNo);

        // The log shows that there is an ID number, not which one.
        var logged = await db.Set<AuditLog>().Where(a => a.EntityType == nameof(Employee) && a.EntityId == first.Id).ToListAsync();
        logged.Should().NotBeEmpty();
        JsonSerializer.Serialize(logged).Should().NotContain(Id(1)).And.Contain($"***{Id(1)[^4..]}");
    }

    [Fact]
    public async Task EmployeeListAgain_UpdatesPeople_AndKeepsTheirCode()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        var before = await PersonAsync(1);
        Counts(await EmployeesAsync(admin, People(), save: true)).Should().Be((0, 0, 2));

        var people = People();
        people[0]["Position"] = "Supervisor";
        people[0]["Email"] = null;
        people[0]["Branch"] = $"{Company} - Tabuk";
        people.Add(Person(3));
        Counts(await EmployeesAsync(admin, people, save: true)).Should().Be((1, 1, 1));

        var after = await PersonAsync(1);
        (after.Id, after.EmployeeNo, after.JobTitle, after.Email, after.Branch!.Name).Should()
            .Be((before.Id, before.EmployeeNo, "Supervisor", before.Email, $"{Company} - Tabuk"));

        // Someone who left does not come back through an old list.
        await using var db = database.CreateContext();
        await db.Set<Employee>().Where(e => e.Id == before.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.EmploymentStatus, EmploymentStatus.Left));
        await EmployeesAsync(admin, people, save: true);
        (await PersonAsync(1)).EmploymentStatus.Should().Be(EmploymentStatus.Left);
    }

    [Fact]
    public async Task NumberOfTheList_IsUsed_AndCannotChangeAfterwards()
    {
        var admin = await SignInAsync();
        var people = People();
        people[0]["Employee No"] = $"HR{_code}";
        await EmployeesAsync(admin, people, save: true);
        (await PersonAsync(1)).EmployeeNo.Should().Be($"HR{_code}");

        people[0]["Employee No"] = $"XX{_code}";
        people[1]["Employee No"] = $"HR{_code}";
        Issues(await EmployeesAsync(admin, people, save: true)).Should()
            .Equal("2 Employee No OtherEmployeeNo", "3 Employee No OtherEmployeeNo");

        var id = (await PersonAsync(1)).Id;
        var form = (await admin.GetFromJsonAsync<Dictionary<string, JsonElement>>($"/api/employees/{id}"))!;
        var input = form.ToDictionary(f => f.Key, f => (object?)f.Value);
        (input["branchId"], input["departmentId"]) = (form["branch"].GetProperty("id"), form["department"].GetProperty("id"));
        input["companyId"] = form["company"].GetProperty("id");
        input["employeeNo"] = "Another";
        var refused = await admin.PutAsJsonAsync($"/api/employees/{id}", input);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("employee_no_fixed");
        input["employeeNo"] = null;
        (await admin.PutAsJsonAsync($"/api/employees/{id}", input)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await PersonAsync(1)).EmployeeNo.Should().Be($"HR{_code}");
    }

    [Theory]
    [InlineData("Iqama No", null, "Iqama No Required")]
    [InlineData("Iqama No", "123456789", "Iqama No WrongValue")]
    [InlineData("Iqama No", "TWICE", "Iqama No TwiceInFile")]
    [InlineData("First Name", ExcelFile.Error, "First Name ExcelError")]
    [InlineData("Phone", "12", "Phone WrongValue")]
    [InlineData("Email", "nobody", "Email WrongValue")]
    [InlineData("Branch", " ", "Branch Required")]
    [InlineData("Position", null, "Position Required")]
    [InlineData("Employment Status", "flying", "Employment Status WrongValue")]
    public async Task OneMistakeInTheEmployeeList_IsNamed_AndNothingIsSaved(string heading, string? value, string expected)
    {
        var people = People();
        people[1][heading] = value == "TWICE" ? Id(1) : value;
        var result = await EmployeesAsync(await SignInAsync(), people, save: true);
        Issues(result).Should().Equal($"3 {expected}");
        result.GetProperty("saved").GetBoolean().Should().BeFalse();
        await using var db = database.CreateContext();
        (await db.Set<Employee>().AnyAsync(e => e.NationalId == Id(1))).Should().BeFalse();
        (await db.Set<Company>().AnyAsync(c => c.NameEn == Company)).Should().BeFalse();
    }

    [Fact]
    public async Task TammFile_AddsVehicles_AndTheNextOneUpdatesThem()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        var choices = await ChoicesAsync();
        var companyOnly = choices[..choices.IndexOf('&', StringComparison.Ordinal)];
        var check = await TammAsync(admin, Cars(), companyOnly, save: false, "Number of vehicles  3");
        Issues(check).Should().BeEmpty();
        Counts(check).Should().Be((2, 0, 0));
        (check.GetProperty("expected").GetInt32(), check.GetProperty("rows").GetInt32()).Should().Be((3, 2), "one row is missing");
        (await CodeAsync(admin, $"{TammPath}?{companyOnly}&save=true", TammFile(Cars()))).Should().Be("import_choices_needed");

        (await TammAsync(admin, Cars(), choices, save: true)).GetProperty("saved").GetBoolean().Should().BeTrue();
        var car = await CarAsync(1);
        (car.Brand, car.Year, car.Color, car.Vin, car.Status, car.TammDriverId, car.VehicleType!.NameEn).Should()
            .Be(("تويوتا", 2023, "ابيض", $"VIN{_code}1".ToUpperInvariant(), VehicleStatus.Active, Id(1), "Car"));
        (await CarAsync(2)).VehicleType!.NameEn.Should().Be("Van");
        (await DocumentsAsync(car.Id)).Should().Equal(
            (VehicleDocumentType.Istimara, car.SequenceNumber, new DateOnly(2012, 9, 17), new DateOnly(2027, 4, 8), true),
            (VehicleDocumentType.Fahas, null, null, new DateOnly(2026, 6, 30), true));
        (await DocumentsAsync((await CarAsync(2)).Id)).Should().ContainSingle("the second has no inspection date");
        Counts(await TammAsync(admin, Cars(), companyOnly, save: true)).Should().Be((0, 0, 2));

        // What people did in the app stays; what Tamm knows better is updated.
        await using var db = database.CreateContext();
        await db.Set<Vehicle>().Where(v => v.Id == car.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(v => v.Status, VehicleStatus.UnderMaintenance));
        var cars = Cars();
        cars.RemoveAt(1);
        cars[0]["Plate Number"] = $"ب {_code} 9";
        cars[0]["License Expiry Date"] = "1449-11-01";
        cars[0]["Inspection Expiry Date"] = "1447-01-15"; // Older than what the system has.
        var next = await TammAsync(admin, cars, companyOnly, save: true);
        Counts(next).Should().Be((0, 1, 0));
        Texts(next, "missing").Should().Equal((await CarAsync(2)).PlateNumber);
        var updated = await CarAsync(1);
        (updated.Id, updated.PlateNumber, updated.Status).Should().Be((car.Id, $"ب {_code} 9", VehicleStatus.UnderMaintenance));
        (await DocumentsAsync(car.Id)).Select(d => (d.Type, d.IsCurrent)).Should().Equal(
            (VehicleDocumentType.Istimara, false), (VehicleDocumentType.Istimara, true), (VehicleDocumentType.Fahas, true));
        (await CarAsync(2)).Status.Should().Be(VehicleStatus.Active, "a missing vehicle is only shown");
    }

    [Fact]
    public async Task VehicleTypedInByHand_IsFoundByItsPlate()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        var plate = $"أ-ب {_code}1";
        var typed = await CreateVehicleAsync(plate);
        Counts(await TammAsync(admin, Cars(), await ChoicesAsync(), save: true)).Should().Be((1, 1, 0));
        (await CarAsync(1)).Id.Should().Be(typed);
    }

    [Theory]
    [InlineData("Plate Number", null, "Plate Number Required")]
    [InlineData("Plate Number", "--", "Plate Number WrongValue")]
    [InlineData("Sequence Number", null, "Sequence Number Required")]
    [InlineData("Sequence Number", "12A", "Sequence Number WrongValue")]
    [InlineData("Sequence Number", "TWICE", "Sequence Number TwiceInFile")]
    [InlineData("Chassis Number", "AB-1234567", "Chassis Number WrongValue")]
    [InlineData("Model Year", "new", "Model Year WrongValue")]
    [InlineData("Model Year", "1900", "Model Year WrongValue")]
    [InlineData("License Expiry Date", "1448-02-31", "License Expiry Date WrongDate")]
    [InlineData("License Expiry Date", "1430-01-01", "License Expiry Date EndBeforeStart")]
    [InlineData("License issuance date", "1470-01-01", "License issuance date DateInFuture")]
    public async Task OneMistakeInTheTammFile_IsNamed_AndNothingIsSaved(string heading, string? value, string expected)
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        var cars = Cars();
        cars[1][heading] = value == "TWICE" ? $"{_digits}01" : value;
        if (heading == "License issuance date") cars[1]["License Expiry Date"] = "1471-01-01";
        var result = await TammAsync(admin, cars, await ChoicesAsync(), save: true);
        Issues(result).Should().Equal($"14 {expected}");
        await using var db = database.CreateContext();
        (await db.Set<Vehicle>().AnyAsync(v => v.PlateNumber.Contains(_code))).Should().BeFalse();
    }

    [Fact]
    public async Task FileOfAnotherCompany_IsRefused()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        await TammAsync(admin, Cars(), await ChoicesAsync(), save: true);
        await using var db = database.CreateContext();
        var other = new Company { NameEn = $"Other {_code}", NameAr = $"Other {_code}" };
        db.Add(other);
        await db.SaveChangesAsync();
        Issues(await TammAsync(admin, Cars(), $"companyId={other.Id}", save: true)).Should()
            .Equal("13 Plate Number OtherCompany", "14 Plate Number OtherCompany");
    }

    [Fact]
    public async Task CompanyOfATammFile_IsChosenOnce_ThenKnownByItsNumber()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        var choices = await ChoicesAsync();
        var types = choices[choices.IndexOf('&', StringComparison.Ordinal)..];
        var line = $"moi number  7{_digits}";
        static (string? Name, bool Recognised) CompanyOf(JsonElement result)
        {
            var company = result.GetProperty("company");
            return (company.ValueKind == JsonValueKind.Null ? null : company.GetProperty("nameEn").GetString(),
                result.GetProperty("recognised").GetBoolean());
        }

        var unknown = await TammAsync(admin, Cars(), "", save: false, line);
        Issues(unknown).Should().BeEmpty();
        CompanyOf(unknown).Should().Be((null, false));
        (await CodeAsync(admin, $"{TammPath}?save=true{types}", TammFile(Cars(), line))).Should().Be("import_choices_needed");
        CompanyOf(await TammAsync(admin, Cars(), choices, save: false, line)).Should().Be((Company, false));
        (await NumberAsync()).Should().BeNull("it was only a check");

        await TammAsync(admin, Cars(), choices, save: true, line);
        (await NumberAsync()).Should().Be($"7{_digits}");
        var next = await TammAsync(admin, Cars(), "", save: true, line);
        CompanyOf(next).Should().Be((Company, true));
        Counts(next).Should().Be((0, 0, 2));

        // Nobody can put the file on another company, or a file with another number on this one.
        await using var db = database.CreateContext();
        var other = new Company { NameEn = $"Other {_code}", NameAr = $"Other {_code}" };
        db.Add(other);
        await db.SaveChangesAsync();
        (await CodeAsync(admin, $"{TammPath}?companyId={other.Id}", TammFile(Cars(), line))).Should().Be("company_has_other_number");
        (await CodeAsync(admin, $"{TammPath}?{choices}", TammFile(Cars(), $"moi number  8{_digits}"))).Should().Be("company_has_other_number");

        async Task<string?> NumberAsync() => (await PersonAsync(1)).Company!.MoiNumber;
    }

    [Fact]
    public async Task OtherFiles_AreRefused()
    {
        var admin = await SignInAsync();
        (await CodeAsync(admin, EmployeePath, ExcelFile.ToContent(Encoding.UTF8.GetBytes("plate;brand")))).Should().Be("import_headings");
        (await CodeAsync(admin, EmployeePath, TammFile(Cars()))).Should().Be("import_headings");
        (await CodeAsync(admin, EmployeePath, ExcelFile.Create(EmployeeHeadings, []))).Should().Be("import_empty");
    }

    [Fact]
    public async Task Imports_NeedEveryPermission_ForAllData()
    {
        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Mine" };
        db.Add(branch);
        await db.SaveChangesAsync();
        var branchAdmin = (await shared.SignInWithUserAsync(Everything, ScopeType.Branch, branch.Id, SharedApi.LongAgo)).Client;
        var noMasters = await SignInAsync(PermissionKeys.VehicleManage, PermissionKeys.VehicleDocumentsManage);
        var noVehicles = await SignInAsync(PermissionKeys.AdminMastersManage);
        var noDocuments = await SignInAsync(PermissionKeys.VehicleManage);

        foreach (var client in new[] { branchAdmin, noMasters, noVehicles })
        {
            (await client.PostAsync(EmployeePath, ExcelFile.Create(EmployeeHeadings, People()))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        foreach (var client in new[] { branchAdmin, noVehicles, noDocuments })
        {
            (await client.PostAsync($"{TammPath}?companyId=1", TammFile(Cars()))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        (await shared.CreateClient().PostAsync(EmployeePath, ExcelFile.Create(EmployeeHeadings, People()))).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await noVehicles.GetAsync("/api/vehicles/drivers")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var car = await CreateVehicleAsync(_code);
        (await branchAdmin.PutAsJsonAsync($"/api/vehicles/{car}/driver", new { employeeId = 1 })).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "the vehicle is of another branch");
    }

    [Fact]
    public async Task Driver_IsSuggested_Confirmed_AndChangedWithHistory()
    {
        var admin = await SignInAsync();
        await EmployeesAsync(admin, People(), save: true);
        await TammAsync(admin, Cars(), await ChoicesAsync(), save: true);
        var (first, second, car) = (await PersonAsync(1), await PersonAsync(2), await CarAsync(1));

        var waiting = await DriversAsync(admin, needsDriver: true);
        waiting.Should().HaveCount(2);
        var suggested = waiting.Single(v => v.GetProperty("id").GetInt64() == car.Id);
        suggested.GetProperty("suggested").GetProperty("id").GetInt64().Should().Be(first.Id);
        waiting.Single(v => v.GetProperty("id").GetInt64() != car.Id).GetProperty("suggested").ValueKind.Should().Be(JsonValueKind.Null);
        suggested.GetRawText().Should().NotContain(Id(1), "ID numbers are not for everyone who assigns vehicles");

        (await SetDriverAsync(admin, car.Id, first.Id)).Should().BeNull();
        (await SetDriverAsync(admin, car.Id, first.Id)).Should().BeNull("again changes nothing");
        (await DriversAsync(admin, needsDriver: true)).Should().ContainSingle();

        // The second works in another branch, and the vehicle follows. An admin of the first branch may do this, also
        // when the second shared the vehicle before; after it the vehicle is not theirs any more (decision Q65).
        await using var db = database.CreateContext();
        (await AssignmentsAsync()).Should().Equal((first.Id, false));
        db.Add(new VehicleAssignment
        {
            VehicleId = car.Id, EmployeeId = second.Id, IsPrimary = false,
            ValidFrom = (await db.Set<VehicleAssignment>().SingleAsync(a => a.VehicleId == car.Id)).ValidFrom,
            AssignmentTypeId = await db.Set<VehicleAssignmentType>().Where(t => t.NameEn == "Permanent").Select(t => t.Id).SingleAsync(),
        });
        await db.SaveChangesAsync();
        var branchAdmin = (await shared.SignInWithUserAsync(Everything, ScopeType.Branch, first.BranchId, SharedApi.LongAgo)).Client;
        (await SetDriverAsync(branchAdmin, car.Id, second.Id)).Should().BeNull();
        (await AssignmentsAsync()).Should().Equal((first.Id, true), (second.Id, true), (second.Id, false));
        (await DriversAsync(admin, needsDriver: false)).Single(v => v.GetProperty("id").GetInt64() == car.Id)
            .GetProperty("branch").GetProperty("id").GetInt64().Should().Be(second.BranchId);
        (await branchAdmin.PutAsJsonAsync($"/api/vehicles/{car.Id}/driver", new { employeeId = first.Id })).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        // A new Tamm file never changes the driver, and a driver who left makes the vehicle wait again.
        await TammAsync(admin, Cars(), await ChoicesAsync(), save: true);
        (await AssignmentsAsync()).Should().Equal((first.Id, true), (second.Id, true), (second.Id, false));
        await db.Set<Employee>().Where(e => e.Id == second.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.EmploymentStatus, EmploymentStatus.Left));
        (await DriversAsync(admin, needsDriver: true)).Single(v => v.GetProperty("id").GetInt64() == car.Id)
            .GetProperty("driverLeft").GetBoolean().Should().BeTrue();
        (await SetDriverAsync(admin, car.Id, first.Id)).Should().BeNull();
        (await AssignmentsAsync()).Should().Equal((first.Id, true), (second.Id, true), (second.Id, true), (first.Id, false));

        async Task<List<(long, bool)>> AssignmentsAsync() =>
            [.. (await db.Set<VehicleAssignment>().AsNoTracking().Where(a => a.VehicleId == car.Id).OrderBy(a => a.Id).ToListAsync())
                .Select(a => (a.EmployeeId, a.EndedAt is not null))];
    }

    private List<Dictionary<string, object?>> People() => [Person(1), Person(2)];

    private Dictionary<string, object?> Person(int number) => new()
    {
        ["Iqama No"] = number == 2 ? double.Parse(Id(2), CultureInfo.InvariantCulture) : Id(number),
        ["First Name"] = "Test ", ["Last Name"] = " Driver", ["First Name Ar"] = "سائق", ["Last Name Ar"] = "تجربة",
        ["Email"] = $"p{number}{_code}@example.test", ["Phone"] = number == 2 ? 500000002 : $"96650000000{number}",
        ["Gender"] = "male", ["Company"] = Company, ["Branch"] = $"{Company} - {(number == 2 ? "Tabuk" : "Riyadh")}",
        ["Department"] = $"Sales {_code}", ["Position"] = "Driver", ["Employment Status"] = "active",
    };

    private List<Dictionary<string, object?>> Cars() =>
    [
        new()
        {
            ["Plate Number"] = $"أ ب {_code} 1", ["Plate Type"] = "Private Car", ["Vehicle Maker"] = "تويوتا", ["Vehicle Model"] = "يارس",
            ["Model Year"] = "2023", ["Sequence Number"] = $"{_digits}01", ["Chassis Number"] = $"vin{_code}1", ["Major Color"] = "ابيض",
            ["vehicle Status"] = "valid", ["Vehicle ownership date"] = "-", ["License issuance date"] = "1433-11-01",
            ["License Expiry Date"] = "1448-11-01", ["Inspection Expiry Date"] = "1448-01-15", ["Actual Driver Id"] = Id(1),
        },
        new()
        {
            ["Plate Number"] = $"أ ب {_code} 2", ["Plate Type"] = "Private Transport", ["Vehicle Maker"] = "ايسوزو",
            ["Vehicle Model"] = "فان", ["Model Year"] = 2012, ["Sequence Number"] = $"{_digits}02", ["Chassis Number"] = $"VIN{_code}2",
            ["License issuance date"] = "1433-11-01", ["License Expiry Date"] = "1448-11-01", ["Inspection Expiry Date"] = "-",
            ["Actual Driver Id"] = "-",
        },
    ];

    private static MultipartFormDataContent TammFile(List<Dictionary<string, object?>> cars, params string[] above) =>
        ExcelFile.Create(TammHeadings, cars, headingsRow: 12, above);

    private async Task<HttpClient> SignInAsync(params string[] permissions) => (await shared.SignInWithUserAsync(
        permissions.Length > 0 ? permissions : Everything, ScopeType.All, null, SharedApi.LongAgo)).Client;

    private static Task<JsonElement> EmployeesAsync(HttpClient client, List<Dictionary<string, object?>> people, bool save) =>
        PostAsync(client, $"{EmployeePath}?save={save}", ExcelFile.Create(EmployeeHeadings, people));

    private static Task<JsonElement> TammAsync(
        HttpClient client, List<Dictionary<string, object?>> cars, string choices, bool save, params string[] above) =>
        PostAsync(client, $"{TammPath}?{choices}&save={save}", TammFile(cars, above));

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, HttpContent content)
    {
        using var response = await client.PostAsync(path, content);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement;
    }

    private static async Task<string?> CodeAsync(HttpClient client, string path, HttpContent content)
    {
        using var response = await client.PostAsync(path, content);
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
    }

    /// <summary>Starts with the company, so the rest can be cut off.</summary>
    private async Task<string> ChoicesAsync()
    {
        await using var db = database.CreateContext();
        var person = await PersonAsync(1);
        var car = await db.Set<VehicleType>().Where(t => t.NameEn == "Car").Select(t => t.Id).SingleAsync();
        var van = await db.Set<VehicleType>().Where(t => t.NameEn == "Van").Select(t => t.Id).SingleAsync();
        return $"companyId={person.CompanyId}&carTypeId={car}&otherTypeId={van}";
    }

    private async Task<Employee> PersonAsync(int number)
    {
        await using var db = database.CreateContext();
        var id = Id(number);
        return await db.Set<Employee>().Include(e => e.Company).Include(e => e.Branch).Include(e => e.Department)
            .SingleAsync(e => e.NationalId == id);
    }

    private async Task<Vehicle> CarAsync(int number)
    {
        await using var db = database.CreateContext();
        var sequence = $"{_digits}{number:00}";
        return await db.Set<Vehicle>().Include(v => v.VehicleType).SingleAsync(v => v.SequenceNumber == sequence);
    }

    private async Task<List<(VehicleDocumentType Type, string?, DateOnly?, DateOnly, bool IsCurrent)>> DocumentsAsync(long vehicleId)
    {
        await using var db = database.CreateContext();
        return [.. (await db.Set<VehicleDocument>().Where(d => d.VehicleId == vehicleId).ToListAsync())
            .OrderBy(d => d.Type).ThenBy(d => d.ExpiryDate).Select(d => (d.Type, d.Reference, d.IssueDate, d.ExpiryDate, d.IsCurrent))];
    }

    private async Task<long> CreateVehicleAsync(string plate)
    {
        await using var db = database.CreateContext();
        var vehicle = new Vehicle
        {
            Brand = "Toyota", Model = "Yaris", Year = 2023,
            VehicleTypeId = await db.Set<VehicleType>().Where(t => t.NameEn == "Car").Select(t => t.Id).SingleAsync(),
        };
        vehicle.SetPlate(plate);
        db.Add(vehicle);
        await db.SaveChangesAsync();
        return vehicle.Id;
    }

    private async Task<JsonElement[]> DriversAsync(HttpClient client, bool needsDriver) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"/api/vehicles/drivers?search={_code}&needsDriver={needsDriver}"))
            .GetProperty("items").EnumerateArray()];

    /// <returns>The code of the refusal, or null.</returns>
    private static async Task<string?> SetDriverAsync(HttpClient client, long vehicleId, long employeeId)
    {
        using var response = await client.PutAsJsonAsync($"/api/vehicles/{vehicleId}/driver", new { employeeId });
        if (response.StatusCode == HttpStatusCode.NoContent) return null;
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
    }

    private static (int Added, int Changed, int Unchanged) Counts(JsonElement result) => (
        result.GetProperty("added").GetInt32(), result.GetProperty("changed").GetInt32(), result.GetProperty("unchanged").GetInt32());

    private static string[] Issues(JsonElement result) =>
        [.. result.GetProperty("issues").EnumerateArray().Select(i => $"{i.GetProperty("row")} {i.GetProperty("column")} {i.GetProperty("problem")}")];

    private static string?[] Texts(JsonElement result, string property) =>
        [.. result.GetProperty(property).EnumerateArray().Select(t => t.GetString())];
}
