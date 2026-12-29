using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Vehicles, their types, documents and assignments, through the API (task 1.7).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class VehicleTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private static readonly string[] Everything =
    [
        PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
        PermissionKeys.VehicleDocumentsManage,
    ];

    private sealed record Place(long BranchId, long DepartmentId);

    private DateOnly Today => DateOnly.FromDateTime(shared.Clock.GetUtcNow().UtcDateTime.AddHours(3)); // Riyadh

    private async Task<HttpClient> SignInAsync(
        ScopeType scope = ScopeType.All, long? placeId = null, params string[] permissions) =>
        (await shared.SignInWithUserAsync(
            permissions is [] ? Everything : permissions, scope, placeId, SharedApi.LongAgo)).Client;

    [Theory]
    [InlineData("GET", "/api/vehicles", PermissionKeys.VehicleView, PermissionKeys.AdminMastersManage)]
    [InlineData("POST", "/api/vehicles", PermissionKeys.VehicleManage, PermissionKeys.VehicleView)]
    [InlineData("PUT", "/api/vehicles/{0}", PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign)]
    [InlineData("GET", "/api/vehicles/{0}/assignments", PermissionKeys.VehicleAssign, PermissionKeys.VehicleView)]
    [InlineData("POST", "/api/vehicles/{0}/assignments", PermissionKeys.VehicleAssign, PermissionKeys.VehicleManage)]
    [InlineData("GET", "/api/vehicles/{0}/documents", PermissionKeys.VehicleView, PermissionKeys.MaintenanceView)]
    [InlineData("POST", "/api/vehicles/{0}/documents", PermissionKeys.VehicleDocumentsManage, PermissionKeys.VehicleManage)]
    [InlineData("GET", "/api/vehicle-types", PermissionKeys.VehicleManage, PermissionKeys.VehicleView)]
    [InlineData("GET", "/api/companies", PermissionKeys.VehicleManage, PermissionKeys.VehicleView)]
    [InlineData("GET", "/api/pick-lists/companies", PermissionKeys.VehicleManage, PermissionKeys.VehicleView)]
    [InlineData("GET", "/api/vehicle-assignment-types", PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign)]
    [InlineData("GET", "/api/pick-lists/vehicle-types", PermissionKeys.VehicleManage, PermissionKeys.VehicleView)]
    [InlineData("GET", "/api/pick-lists/vehicle-assignment-types", PermissionKeys.VehicleAssign, PermissionKeys.VehicleView)]
    public async Task EachEndpoint_NeedsItsPermission(string method, string pathFormat, string right, string wrong)
    {
        var path = string.Format(pathFormat, await CreateVehicleAsync());
        var input = await VehicleInputAsync(); // Valid for vehicles, incomplete for the rest.
        Task<HttpResponseMessage> CallAsync(HttpClient client) => client.SendAsync(new(new(method), path)
        {
            Content = method == "GET" ? null : JsonContent.Create(input),
        });

        (await CallAsync(shared.CreateClient())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await CallAsync(await SignInAsync(permissions: wrong))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CallAsync(await SignInAsync(permissions: right))).StatusCode.Should().Be((method, pathFormat) switch
        {
            ("GET", _) => HttpStatusCode.OK,
            ("POST", "/api/vehicles") => HttpStatusCode.Created,
            ("PUT", _) => HttpStatusCode.Conflict, // Without the version.
            _ => HttpStatusCode.BadRequest,
        });
    }

    [Fact]
    public async Task Vehicle_CanBeAddedChangedFoundAndDeactivated()
    {
        var admin = await SignInAsync();
        var input = await VehicleInputAsync();
        input["latestOdometer"] = 45000;
        input["latestOdometerDate"] = Today;
        var created = await SendAsync(admin, HttpMethod.Post, "/api/vehicles", input, HttpStatusCode.Created);

        var id = Id(created);
        created.GetProperty("vehicleNo").GetString().Should().Be($"VEH-{id:000000}");
        created.GetProperty("vin").GetString().Should().Be(((string)input["vin"]!).ToUpperInvariant());
        foreach (var search in new[] { created.GetProperty("vehicleNo").GetString()!, (string)input["plateNumber"]!, (string)input["vin"]! })
        {
            (await ListAsync(admin, search)).Should().Equal(id);
        }

        input["status"] = "Inactive";
        input["latestOdometer"] = null;
        input["rowVersion"] = Version(created);
        var changed = await SendAsync(admin, HttpMethod.Put, $"/api/vehicles/{id}", input, HttpStatusCode.OK);
        changed.GetProperty("latestOdometerDate").ValueKind.Should().Be(JsonValueKind.Null);
        (await ListAsync(admin, (string)input["plateNumber"]!)).Should().BeEmpty();
        (await ListAsync(admin, $"{input["plateNumber"]}&includeInactive=true")).Should().Equal(id);
        await SendAsync(admin, HttpMethod.Put, $"/api/vehicles/{id}", input, HttpStatusCode.Conflict); // The old version.
        (await admin.DeleteAsync($"/api/vehicles/{id}")).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task DuplicatePlateOrVin_IsRefused_ButThePlateOfADisposedVehicleIsFree()
    {
        var admin = await SignInAsync();
        var first = await VehicleInputAsync();
        var created = await SendAsync(admin, HttpMethod.Post, "/api/vehicles", first, HttpStatusCode.Created);

        var second = await VehicleInputAsync();
        second["plateNumber"] = $" {((string)first["plateNumber"]!).ToUpperInvariant().Replace(' ', '-')}";
        (await RefusedAsync(admin, "/api/vehicles", second)).Should().Be(("duplicate", "plateNumber"));

        first["status"] = "Disposed";
        first["rowVersion"] = Version(created);
        var disposed = await SendAsync(admin, HttpMethod.Put, $"/api/vehicles/{Id(created)}", first, HttpStatusCode.OK);
        await SendAsync(admin, HttpMethod.Post, "/api/vehicles", second, HttpStatusCode.Created);

        // It cannot come back while another vehicle has the plate.
        first["status"] = "Active";
        first["rowVersion"] = Version(disposed);
        (await RefusedAsync(admin, $"/api/vehicles/{Id(created)}", first, HttpMethod.Put)).Should().Be(("duplicate", "plateNumber"));

        var third = await VehicleInputAsync();
        third["vin"] = ((string)first["vin"]!).ToUpperInvariant();
        (await RefusedAsync(admin, "/api/vehicles", third)).Should().Be(("duplicate", "vin"));
        third["vin"] = null;
        await SendAsync(admin, HttpMethod.Post, "/api/vehicles", third, HttpStatusCode.Created);
        var fourth = await VehicleInputAsync();
        fourth["vin"] = " ".Trim();
        await SendAsync(admin, HttpMethod.Post, "/api/vehicles", fourth, HttpStatusCode.Created); // Two without a VIN.
    }

    [Fact]
    public async Task Vehicle_WithWrongInput_IsRefused()
    {
        var admin = await SignInAsync();
        async Task<Dictionary<string, object?>> WithAsync(string field, object? value)
        {
            var input = await VehicleInputAsync();
            input[field] = value;
            return input;
        }

        foreach (var (field, value) in new (string, object?)[]
        {
            ("plateNumber", ""), ("brand", " "), ("year", 1800), ("vin", "has space 1"), ("status", "Flying"),
            ("ownership", 1), ("latestOdometer", -1), ("vehicleTypeId", 0), ("companyId", 0),
        })
        {
            await SendAsync(admin, HttpMethod.Post, "/api/vehicles", await WithAsync(field, value), HttpStatusCode.BadRequest);
        }

        (await RefusedAsync(admin, "/api/vehicles", await WithAsync("plateNumber", "--"))).Should().Be(("invalid_plate", "plateNumber"));
        (await RefusedAsync(admin, "/api/vehicles", await WithAsync("latestOdometer", 5))).Should().Be(("odometer_date_needed", "latestOdometerDate"));
        (await RefusedAsync(admin, "/api/vehicles", await WithAsync("latestOdometerDate", Today.AddDays(1)))).Should().Be(("date_in_future", "latestOdometerDate"));
        (await RefusedAsync(admin, "/api/vehicles", await WithAsync("vehicleTypeId", long.MaxValue))).Should().Be(("unknown_reference", "vehicleTypeId"));
        (await RefusedAsync(admin, "/api/vehicles", await WithAsync("companyId", long.MaxValue))).Should().Be(("unknown_reference", "companyId"));
    }

    [Fact]
    public async Task Types_StartWithTheAgreedOnes_AndTheAdminManagesThem()
    {
        var admin = await SignInAsync();
        (await NamesAsync(admin, "/api/pick-lists/vehicle-types")).Should().Contain(["Car", "Van", "Truck"]);
        (await NamesAsync(admin, "/api/pick-lists/vehicle-assignment-types")).Should().Contain(["Permanent", "Temporary", "Pool (shared)"]);

        var code = SharedApi.NewCode();
        var input = new Dictionary<string, object?> { ["nameEn"] = code, ["nameAr"] = $"رافعة {code}", ["isActive"] = true };
        var created = await SendAsync(admin, HttpMethod.Post, "/api/vehicle-types", input, HttpStatusCode.Created);
        (await RefusedAsync(admin, "/api/vehicle-types", input))!.Value.Code.Should().Be("duplicate");

        var vehicle = await VehicleInputAsync();
        vehicle["vehicleTypeId"] = Id(created);
        var saved = await SendAsync(admin, HttpMethod.Post, "/api/vehicles", vehicle, HttpStatusCode.Created);
        input["isActive"] = false;
        input["rowVersion"] = Version(created);
        await SendAsync(admin, HttpMethod.Put, $"/api/vehicle-types/{Id(created)}", input, HttpStatusCode.OK);
        (await NamesAsync(admin, "/api/pick-lists/vehicle-types")).Should().NotContain(code);

        // The vehicle keeps its type, but a new vehicle cannot get it.
        vehicle["rowVersion"] = Version(saved);
        await SendAsync(admin, HttpMethod.Put, $"/api/vehicles/{Id(saved)}", vehicle, HttpStatusCode.OK);
        vehicle["plateNumber"] = SharedApi.NewCode();
        vehicle["vin"] = null;
        (await RefusedAsync(admin, "/api/vehicles", vehicle)).Should().Be(("unknown_reference", "vehicleTypeId"));

        var branchAdmin = await SignInAsync(ScopeType.Branch, (await CreatePlaceAsync()).BranchId);
        input["nameEn"] = input["nameAr"] = SharedApi.NewCode();
        (await RefusedAsync(branchAdmin, "/api/vehicle-types", input))!.Value.Code.Should().Be("outside_your_scope");
    }

    [Fact]
    public async Task Vehicle_BelongsToACompany_AndIsFoundByIt()
    {
        var admin = await SignInAsync();
        var name = SharedApi.NewCode();
        var input = await VehicleInputAsync();
        input["companyId"] = await CreateCompanyAsync(name);
        var created = await SendAsync(admin, HttpMethod.Post, "/api/vehicles", input, HttpStatusCode.Created);

        created.GetProperty("company").GetProperty("nameEn").GetString().Should().Be(name);
        (await ListAsync(admin, name)).Should().Equal(Id(created));
        (await ListAsync(admin, $"شركة {name}")).Should().Equal(Id(created));
        (await NamesAsync(admin, "/api/pick-lists/companies")).Should().NotBeEmpty();

        // One from before there were companies is still shown.
        var old = await admin.GetFromJsonAsync<JsonElement>($"/api/vehicles/{await CreateVehicleAsync()}");
        old.GetProperty("company").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task BranchAdmin_WorksOnlyWithVehiclesOfTheBranch()
    {
        var (mine, other) = (await CreatePlaceAsync(), await CreatePlaceAsync());
        var (myVehicle, otherVehicle) = (await CreateVehicleAsync(mine), await CreateVehicleAsync(other));
        var noDriver = await CreateVehicleAsync();
        var branchAdmin = await SignInAsync(ScopeType.Branch, mine.BranchId);
        var departmentAdmin = await SignInAsync(ScopeType.Department, mine.DepartmentId);

        (await ListAsync(branchAdmin, "")).Should().Equal(myVehicle);
        (await ListAsync(departmentAdmin, "")).Should().Equal(myVehicle);
        foreach (var path in new[] { "", "/assignments", "/documents" })
        {
            (await branchAdmin.GetAsync($"/api/vehicles/{myVehicle}{path}")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await branchAdmin.GetAsync($"/api/vehicles/{otherVehicle}{path}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await branchAdmin.GetAsync($"/api/vehicles/{noDriver}")).StatusCode.Should().Be(HttpStatusCode.NotFound, "it is in no branch");
        await SendAsync(branchAdmin, HttpMethod.Post, $"/api/vehicles/{otherVehicle}/assignments",
            await AssignmentInputAsync(await CreateEmployeeAsync(mine)), HttpStatusCode.NotFound);
        await SendAsync(branchAdmin, HttpMethod.Post, $"/api/vehicles/{otherVehicle}/documents",
            DocumentInput(Today.AddYears(1)), HttpStatusCode.NotFound);
        (await RefusedAsync(branchAdmin, "/api/vehicles", await VehicleInputAsync()))!.Value.Code.Should().Be("outside_your_scope");
    }

    [Fact]
    public async Task Employee_SeesOnlyTheVehicleAssignedToday_AndCannotChangeIt()
    {
        var place = await CreatePlaceAsync();
        var (vehicle, upcoming) = (await CreateVehicleAsync(), await CreateVehicleAsync());
        await CreateVehicleAsync();
        var employee = await CreateEmployeeAsync(place);
        var (driver, _, userId) = await shared.SignInWithUserAsync(Everything, ScopeType.Own, null, SharedApi.LongAgo);
        await using (var db = database.CreateContext())
        {
            await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(set => set.SetProperty(u => u.EmployeeId, employee));
        }

        (await ListAsync(driver, "")).Should().BeEmpty();
        var admin = await SignInAsync();
        var path = $"/api/vehicles/{vehicle}/assignments";
        var added = await SendAsync(admin, HttpMethod.Post, path, await AssignmentInputAsync(employee), HttpStatusCode.Created);
        await SendAsync(admin, HttpMethod.Post, $"/api/vehicles/{upcoming}/assignments",
            await AssignmentInputAsync(employee, Today.AddDays(1)), HttpStatusCode.Created);

        (await ListAsync(driver, "")).Should().Equal(vehicle);
        (await driver.GetAsync($"/api/vehicles/{vehicle}/documents")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await driver.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound, "Own gives no right to manage");
        var input = await VehicleInputAsync();
        input["rowVersion"] = Version(await admin.GetFromJsonAsync<JsonElement>($"/api/vehicles/{vehicle}"));
        await SendAsync(driver, HttpMethod.Put, $"/api/vehicles/{vehicle}", input, HttpStatusCode.NotFound);

        await EndNowAsync(admin, path, added);
        (await ListAsync(driver, "")).Should().BeEmpty();
    }

    [Fact]
    public async Task Assignments_SeveralEmployeesShare_ButNotTheSameOneTwice()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/assignments";
        var (first, second) = (await CreateEmployeeAsync(place), await CreateEmployeeAsync(place));

        var added = await SendAsync(admin, HttpMethod.Post, path, await AssignmentInputAsync(first, Today, Today.AddDays(5)), HttpStatusCode.Created);
        await SendAsync(admin, HttpMethod.Post, path, await AssignmentInputAsync(second), HttpStatusCode.Created);

        // The last day still counts, the day after is free.
        (await RefusedAsync(admin, path, await AssignmentInputAsync(first, Today.AddDays(5)))).Should().Be(("already_assigned", "employeeId"));
        await SendAsync(admin, HttpMethod.Post, path, await AssignmentInputAsync(first, Today.AddDays(6)), HttpStatusCode.Created);
        var longer = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(6), ["rowVersion"] = Version(added) };
        (await RefusedAsync(admin, $"{path}/{Id(added)}/end", longer, HttpMethod.Put))!.Value.Code.Should().Be("already_assigned");
    }

    [Fact]
    public async Task Assignment_EndedOrChanged_StaysInTheHistory()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/assignments";
        var employee = await CreateEmployeeAsync(place);
        var input = await AssignmentInputAsync(employee);
        input["remarks"] = "  first  ";
        var added = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);

        var end = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(3), ["rowVersion"] = Version(added) };
        var changed = await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(added)}/end", end, HttpStatusCode.OK);
        await EndNowAsync(admin, path, changed);
        input["remarks"] = "second";
        await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);

        var history = (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().ToList();
        history.Select(a => (a.GetProperty("status").GetString(), a.GetProperty("remarks").GetString()))
            .Should().Equal(("Active", "second"), ("Ended", "first"));
        history[0].GetProperty("endedAt").ValueKind.Should().Be(JsonValueKind.Null);
        history[1].GetProperty("endedAt").GetDateTime().Should()
            .BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5), "the history shows the real last day, not the planned one");
        history[1].GetProperty("employee").GetProperty("id").GetInt64().Should().Be(employee);
        (await admin.DeleteAsync($"{path}/{Id(added)}")).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task Vehicle_IsInTheBranchOfItsMainDriver_AndFollows()
    {
        var admin = await SignInAsync();
        var (first, second) = (await CreatePlaceAsync(), await CreatePlaceAsync());
        var (firstAdmin, secondAdmin) = (await SignInAsync(ScopeType.Branch, first.BranchId), await SignInAsync(ScopeType.Department, second.DepartmentId));
        var vehicle = await CreateVehicleAsync();
        var path = $"/api/vehicles/{vehicle}/assignments";
        (await PlaceAsync()).Should().BeNull("nobody drives it");

        // Someone who only shares the vehicle, or who starts later, does not count.
        await SendAsync(admin, HttpMethod.Post, path, await AssignmentInputAsync(await CreateEmployeeAsync(second)), HttpStatusCode.Created);
        var later = await AssignmentInputAsync(await CreateEmployeeAsync(second), Today.AddDays(2));
        later["isPrimary"] = true;
        await SendAsync(admin, HttpMethod.Post, path, later, HttpStatusCode.Created);
        (await PlaceAsync()).Should().BeNull();
        (await ListAsync(secondAdmin, "")).Should().BeEmpty();

        var driver = await CreateEmployeeAsync(first);
        var main = await AssignmentInputAsync(driver, Today, Today.AddDays(1));
        main["isPrimary"] = true;
        var added = await SendAsync(admin, HttpMethod.Post, path, main, HttpStatusCode.Created);
        (await PlaceAsync()).Should().Be(first);
        (await ListAsync(firstAdmin, "")).Should().Equal(vehicle);
        (await ListAsync(secondAdmin, "")).Should().BeEmpty();

        // The employee moves in the master list, and the vehicle goes along.
        await using (var db = database.CreateContext())
        {
            await db.Set<Employee>().Where(e => e.Id == driver).ExecuteUpdateAsync(set => set
                .SetProperty(e => e.BranchId, second.BranchId).SetProperty(e => e.DepartmentId, second.DepartmentId));
        }

        (await PlaceAsync()).Should().Be(second);
        (await ListAsync(firstAdmin, "")).Should().BeEmpty();
        (await ListAsync(secondAdmin, "")).Should().Equal(vehicle);

        await EndNowAsync(secondAdmin, path, added);
        (await PlaceAsync()).Should().BeNull();
        (await ListAsync(secondAdmin, "")).Should().BeEmpty();

        async Task<Place?> PlaceAsync()
        {
            var view = await admin.GetFromJsonAsync<JsonElement>($"/api/vehicles/{vehicle}");
            var branch = view.GetProperty("branch");
            view.GetProperty("department").ValueKind.Should().Be(branch.ValueKind);
            return branch.ValueKind == JsonValueKind.Null ? null : new Place(Id(branch), Id(view.GetProperty("department")));
        }
    }

    [Fact]
    public async Task Assignment_Late_NeedsAReason()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/assignments";

        var late = await AssignmentInputAsync(await CreateEmployeeAsync(place), Today.AddDays(-2));
        late["remarks"] = "  ";
        (await RefusedAsync(admin, path, late)).Should().Be(("late_entry_reason", "remarks"));
        late["remarks"] = "The admin was away";
        var noDay = new Dictionary<string, object?>(late);
        noDay.Remove("validFrom");
        await SendAsync(admin, HttpMethod.Post, path, noDay, HttpStatusCode.BadRequest);
        var added = await SendAsync(admin, HttpMethod.Post, path, late, HttpStatusCode.Created);
        added.GetProperty("status").GetString().Should().Be("Active");

        var other = await AssignmentInputAsync(await CreateEmployeeAsync(await CreatePlaceAsync()));
        await SendAsync(admin, HttpMethod.Post, path, other, HttpStatusCode.Created); // Another branch needs none (decision Q65).
    }

    [Fact]
    public async Task Assignment_FollowsItsTypeAndHasOneMainDriver()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/assignments";
        var temporary = await AssignmentInputAsync(await CreateEmployeeAsync(place), type: "Temporary");
        (await RefusedAsync(admin, path, temporary)).Should().Be(("last_day_needed", "validTo"));
        temporary["validTo"] = Today.AddDays(2);
        temporary["isPrimary"] = true;
        var added = await SendAsync(admin, HttpMethod.Post, path, temporary, HttpStatusCode.Created);
        var noEnd = new Dictionary<string, object?> { ["validTo"] = null, ["rowVersion"] = Version(added) };
        (await RefusedAsync(admin, $"{path}/{Id(added)}/end", noEnd, HttpMethod.Put))!.Value.Code.Should().Be("last_day_needed");

        var main = await AssignmentInputAsync(await CreateEmployeeAsync(place));
        main["isPrimary"] = true;
        (await RefusedAsync(admin, path, main)).Should().Be(("already_has_main_user", "isPrimary"));
        main["validFrom"] = Today.AddDays(3);
        await SendAsync(admin, HttpMethod.Post, path, main, HttpStatusCode.Created);

        var gone = await AssignmentInputAsync(await CreateEmployeeAsync(place, EmploymentStatus.Left));
        (await RefusedAsync(admin, path, gone)).Should().Be(("unknown_reference", "employeeId"));
        var wrongType = await AssignmentInputAsync(await CreateEmployeeAsync(place));
        wrongType["assignmentTypeId"] = long.MaxValue;
        (await RefusedAsync(admin, path, wrongType)).Should().Be(("unknown_reference", "assignmentTypeId"));
    }

    [Fact]
    public async Task Assignment_SavedTwiceAtTheSameMoment_IsStoredOnce()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/assignments";
        var input = await AssignmentInputAsync(await CreateEmployeeAsync(place));

        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => admin.PostAsJsonAsync(path, input)));

        answers.Select(a => a.StatusCode).Order().Should().Equal(
            [HttpStatusCode.Created, .. Enumerable.Repeat(HttpStatusCode.Conflict, 7)]);
        (await admin.GetFromJsonAsync<JsonElement>(path)).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Vehicle_InUse_CannotBeDisposed_AndADisposedOneCannotBeAssigned()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var input = await VehicleInputAsync();
        var created = await SendAsync(admin, HttpMethod.Post, "/api/vehicles", input, HttpStatusCode.Created);
        var path = $"/api/vehicles/{Id(created)}";
        var assignment = await AssignmentInputAsync(await CreateEmployeeAsync(place));
        var added = await SendAsync(admin, HttpMethod.Post, $"{path}/assignments", assignment, HttpStatusCode.Created);

        input["status"] = "Disposed";
        input["rowVersion"] = Version(created);
        (await RefusedAsync(admin, path, input, HttpMethod.Put)).Should().Be(("vehicle_still_assigned", "status"));
        (await admin.GetFromJsonAsync<JsonElement>(path)).GetProperty("status").GetString().Should().Be("Active");

        await EndNowAsync(admin, $"{path}/assignments", added);
        await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.OK);
        (await RefusedAsync(admin, $"{path}/assignments", assignment))!.Value.Code.Should().Be("vehicle_not_in_use");
    }

    [Fact]
    public async Task Document_Renewed_KeepsTheOldOne()
    {
        var admin = await SignInAsync();
        var place = await CreatePlaceAsync();
        var vehicle = await CreateVehicleAsync();
        var path = $"/api/vehicles/{vehicle}/documents";
        async Task<bool> WarnsAsync() => (await admin.GetFromJsonAsync<JsonElement>($"/api/vehicles/{vehicle}"))
            .GetProperty("hasExpiredDocument").GetBoolean();

        var input = DocumentInput(Today.AddDays(-1));
        input["responsibleEmployeeId"] = await CreateEmployeeAsync(place);
        var old = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);
        old.GetProperty("status").GetString().Should().Be("Expired");
        (await WarnsAsync()).Should().BeTrue();

        (await RefusedAsync(admin, path, input)).Should().Be(("renewal_not_later", "expiryDate"));
        await SendAsync(admin, HttpMethod.Post, path, DocumentInput(Today), HttpStatusCode.Created);
        await SendAsync(admin, HttpMethod.Post, path, DocumentInput(Today, "Fahas"), HttpStatusCode.Created);

        (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray()
            .Select(d => $"{d.GetProperty("type").GetString()} {d.GetProperty("status").GetString()}")
            .Should().Equal("Fahas Valid", "Insurance Valid", "Insurance Replaced");
        (await WarnsAsync()).Should().BeFalse("the last day still counts");
        input["rowVersion"] = Version((await admin.GetFromJsonAsync<JsonElement>(path))[2]);
        (await RefusedAsync(admin, $"{path}/{Id(old)}", input, HttpMethod.Put))!.Value.Code.Should().Be("already_ended");
        (await admin.DeleteAsync($"{path}/{Id(old)}")).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task Document_IsCheckedAndCanBeCorrected()
    {
        var admin = await SignInAsync();
        var path = $"/api/vehicles/{await CreateVehicleAsync()}/documents";

        foreach (var field in new[] { "type", "expiryDate" })
        {
            var incomplete = DocumentInput(Today);
            incomplete.Remove(field);
            await SendAsync(admin, HttpMethod.Post, path, incomplete, HttpStatusCode.BadRequest);
        }

        var input = DocumentInput(Today.AddDays(10), "Other");
        (await RefusedAsync(admin, path, input)).Should().Be(("document_name_needed", "name"));
        input["name"] = "Operating card";
        input["issueDate"] = Today.AddDays(1);
        (await RefusedAsync(admin, path, input)).Should().Be(("date_in_future", "issueDate"));
        input["issueDate"] = Today;
        input["expiryDate"] = Today.AddDays(-1);
        (await RefusedAsync(admin, path, input)).Should().Be(("end_before_start", "expiryDate"));
        input["expiryDate"] = Today.AddDays(100);
        var added = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);

        // Another "other" document does not replace it.
        input["name"] = "Permit";
        var permit = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);
        (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray()
            .Should().OnlyContain(d => d.GetProperty("status").GetString() == "Valid");

        input["expiryDate"] = Today.AddDays(50);
        await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(permit)}", input, HttpStatusCode.Conflict); // Without the version.
        input["rowVersion"] = Version(permit);
        (await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(permit)}", input, HttpStatusCode.OK))
            .GetProperty("expiryDate").GetString().Should().Be(Today.AddDays(50).ToString("yyyy-MM-dd"));

        input["name"] = "Operating card";
        input["rowVersion"] = Version(added);
        var otherVehicle = await CreateVehicleAsync();
        await SendAsync(admin, HttpMethod.Put, $"/api/vehicles/{otherVehicle}/documents/{Id(added)}", input, HttpStatusCode.NotFound);
        input["rowVersion"] = Version((await admin.GetFromJsonAsync<JsonElement>(path))[1]);
        (await RefusedAsync(admin, $"{path}/{Id(permit)}", input, HttpMethod.Put)).Should().Be(("duplicate", "type"));
    }

    private static long Id(JsonElement record) => record.GetProperty("id").GetInt64();

    private static string? Version(JsonElement record) => record.GetProperty("rowVersion").GetString();

    private async Task<Dictionary<string, object?>> VehicleInputAsync() => new()
    {
        ["plateNumber"] = $"{SharedApi.NewCode()[..6]} {SharedApi.NewCode()[..6]}", ["brand"] = "Toyota", ["model"] = "Hilux",
        ["year"] = 2024, ["vin"] = SharedApi.NewCode(), ["vehicleTypeId"] = await TypeIdAsync<VehicleType>("Car"),
        ["companyId"] = await CreateCompanyAsync(SharedApi.NewCode()),
        ["ownership"] = "Company", ["status"] = "Active",
    };

    private async Task<long> CreateCompanyAsync(string name)
    {
        await using var db = database.CreateContext();
        var company = new Company { NameEn = name, NameAr = $"شركة {name}" };
        db.Add(company);
        await db.SaveChangesAsync();
        return company.Id;
    }

    private async Task<Dictionary<string, object?>> AssignmentInputAsync(
        long employeeId, DateOnly? from = null, DateOnly? to = null, string type = "Permanent") => new()
    {
        ["employeeId"] = employeeId, ["assignmentTypeId"] = await TypeIdAsync<VehicleAssignmentType>(type),
        ["isPrimary"] = false, ["validFrom"] = from ?? Today, ["validTo"] = to,
    };

    private static Dictionary<string, object?> DocumentInput(DateOnly expiry, string type = "Insurance") => new()
    {
        ["type"] = type, ["provider"] = "Test Insurer", ["reference"] = "POL-1", ["expiryDate"] = expiry,
    };

    private async Task<long> TypeIdAsync<T>(string name) where T : Fems.Domain.Common.Lookup
    {
        await using var db = database.CreateContext();
        return await db.Set<T>().Where(t => t.NameEn == name).Select(t => t.Id).SingleAsync();
    }

    private async Task<Place> CreatePlaceAsync()
    {
        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Branch" };
        db.Add(branch);
        await db.SaveChangesAsync();
        var department = new Department { Code = SharedApi.NewCode(), Name = "Department", BranchId = branch.Id };
        db.Add(department);
        await db.SaveChangesAsync();
        return new Place(branch.Id, department.Id);
    }

    private async Task<long> CreateEmployeeAsync(Place place, EmploymentStatus status = EmploymentStatus.Active)
    {
        await using var db = database.CreateContext();
        var employee = new Employee
        {
            EmployeeNo = SharedApi.NewCode(), Name = "Test Driver", JobTitle = "Driver", Mobile = "+966500000000",
            BranchId = place.BranchId, DepartmentId = place.DepartmentId, EmploymentStatus = status,
        };
        db.Add(employee);
        await db.SaveChangesAsync();
        return employee.Id;
    }

    /// <param name="place">Where its main driver works. Without it the vehicle has no driver.</param>
    private async Task<long> CreateVehicleAsync(Place? place = null)
    {
        var driver = place is null ? (long?)null : await CreateEmployeeAsync(place);
        await using var db = database.CreateContext();
        var vehicle = new Vehicle
        {
            Brand = "Toyota", Model = "Hilux", Year = 2024,
            VehicleTypeId = await TypeIdAsync<VehicleType>("Car"),
        };
        vehicle.SetPlate(SharedApi.NewCode());
        db.Add(vehicle);
        await db.SaveChangesAsync();
        if (driver is { } employeeId)
        {
            db.Add(new VehicleAssignment
            {
                VehicleId = vehicle.Id, EmployeeId = employeeId, IsPrimary = true, ValidFrom = Today,
                AssignmentTypeId = await TypeIdAsync<VehicleAssignmentType>("Permanent"),
            });
            await db.SaveChangesAsync();
        }

        return vehicle.Id;
    }

    private static Task<JsonElement> EndNowAsync(HttpClient admin, string path, JsonElement record) => SendAsync(
        admin, HttpMethod.Put, $"{path}/{Id(record)}/end",
        new() { ["endNow"] = true, ["rowVersion"] = Version(record) }, HttpStatusCode.OK);

    private static async Task<long[]> ListAsync(HttpClient client, string search) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"/api/vehicles?search={search}")).GetProperty("items").EnumerateArray().Select(Id)];

    private static async Task<string?[]> NamesAsync(HttpClient client, string path) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().Select(t => t.GetProperty("nameEn").GetString())];

    private static async Task<(string? Code, string? Field)?> RefusedAsync(
        HttpClient client, string path, Dictionary<string, object?> input, HttpMethod? method = null)
    {
        var problem = await SendAsync(client, method ?? HttpMethod.Post, path, input, HttpStatusCode.Conflict);
        return (problem.GetProperty("code").GetString(), problem.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    private static async Task<JsonElement> SendAsync(
        HttpClient client, HttpMethod method, string path, Dictionary<string, object?> input, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(input) };
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return body == "" ? default : JsonDocument.Parse(body).RootElement;
    }
}
