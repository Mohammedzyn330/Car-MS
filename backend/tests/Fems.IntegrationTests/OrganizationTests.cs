using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.IntegrationTests.Database;

namespace Fems.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public sealed class OrganizationTests(SharedApi shared) : IClassFixture<SharedApi>
{
    private const string Iban = "SA0380000000608010167519";

    private Task<(HttpClient Client, long RoleId, long UserId)> SignInAsync(
        string permission, ScopeType scope = ScopeType.All, long? placeId = null) =>
        shared.SignInWithUserAsync([permission], scope, placeId, SharedApi.LongAgo);

    private async Task<HttpClient> AdminAsync() => (await SignInAsync(PermissionKeys.AdminMastersManage)).Client;

    [Theory]
    [InlineData("/api/branches")]
    [InlineData("/api/departments")]
    [InlineData("/api/employees")]
    [InlineData("/api/vendors")]
    public async Task EachKind_CanBeAddedChangedFoundAndDeactivated(string path)
    {
        var admin = await AdminAsync();
        var input = await NewInputAsync(admin, path);

        var created = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);
        var id = created.GetProperty("id").GetInt64();
        input["name"] = $"  {SharedApi.NewCode()} شركة  ";
        input["rowVersion"] = created.GetProperty("rowVersion").GetString();
        var changed = await SendAsync(admin, HttpMethod.Put, $"{path}/{id}", input, HttpStatusCode.OK);

        var name = ((string)input["name"]!).Trim();
        changed.GetProperty("name").GetString().Should().Be(name);
        (await ListAsync(admin, $"{path}?search={Uri.EscapeDataString(name)}")).Should().Equal(id);

        if (path == "/api/employees") input["employmentStatus"] = "Left";
        else input["isActive"] = false;
        input["rowVersion"] = changed.GetProperty("rowVersion").GetString();
        await SendAsync(admin, HttpMethod.Put, $"{path}/{id}", input, HttpStatusCode.OK);

        (await ListAsync(admin, $"{path}?search={Uri.EscapeDataString(name)}")).Should().BeEmpty();
        (await ListAsync(admin, $"{path}?includeInactive=true&search={Uri.EscapeDataString(name)}")).Should().Equal(id);
        (await admin.DeleteAsync($"{path}/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/branches", "code")]
    [InlineData("/api/departments", "code")]
    [InlineData("/api/employees", "employeeNo")]
    [InlineData("/api/vendors", "code")]
    public async Task DuplicateCode_IsRefused_AlsoWithOtherCapitals(string path, string field)
    {
        var admin = await AdminAsync();
        var input = await NewInputAsync(admin, path);
        await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Created);

        input[field] = ((string)input[field]!).ToUpperInvariant() + " ";
        var problem = await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.Conflict);

        problem.GetProperty("code").GetString().Should().Be("duplicate");
        problem.GetProperty("field").GetString().Should().Be(field);
    }

    [Fact]
    public async Task ChangeBasedOnAnOldVersion_IsRefused()
    {
        var admin = await AdminAsync();
        var input = await NewInputAsync(admin, "/api/branches");
        var created = await SendAsync(admin, HttpMethod.Post, "/api/branches", input, HttpStatusCode.Created);
        var path = $"/api/branches/{created.GetProperty("id").GetInt64()}";

        var missing = await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.Conflict);
        input["rowVersion"] = created.GetProperty("rowVersion").GetString();
        input["address"] = "first";
        await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.OK);
        input["address"] = "second";
        var old = await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.Conflict);

        missing.GetProperty("code").GetString().Should().Be("changed_by_someone_else");
        old.GetProperty("code").GetString().Should().Be("changed_by_someone_else");
        (await admin.GetFromJsonAsync<JsonElement>(path)).GetProperty("address").GetString().Should().Be("first");
    }

    [Theory]
    [InlineData("/api/branches", "code", "")]
    [InlineData("/api/branches", "name", "   ")]
    [InlineData("/api/branches", "phone", "call me")]
    [InlineData("/api/branches", "email", "not-an-email")]
    [InlineData("/api/vendors", "vatNumber", "12345")]
    [InlineData("/api/vendors", "type", "Bakery")]
    [InlineData("/api/vendors", "type", 1)]
    [InlineData("/api/employees", "mobile", null)]
    [InlineData("/api/employees", "employmentStatus", "Unknown")]
    [InlineData("/api/employees", "branchId", 0)]
    public async Task WrongInput_IsRefused(string path, string field, object? value)
    {
        var admin = await AdminAsync();
        var input = await NewInputAsync(admin, path);
        input[field] = value;

        await SendAsync(admin, HttpMethod.Post, path, input, HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task List_WithWrongPaging_IsRefused(string query) =>
        (await (await AdminAsync()).GetAsync($"/api/branches?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task List_IsPagedAndSearchedOnTheServer()
    {
        var admin = await AdminAsync();
        var common = SharedApi.NewCode();
        var ids = new List<long>();
        foreach (var number in Enumerable.Range(1, 5))
        {
            var input = await NewInputAsync(admin, "/api/branches");
            input["name"] = $"{common}% {number}";
            ids.Add((await SendAsync(admin, HttpMethod.Post, "/api/branches", input, HttpStatusCode.Created))
                .GetProperty("id").GetInt64());
        }

        (await ListAsync(admin, $"/api/branches?search={common}&pageSize=2&page=1")).Should().Equal(ids[0], ids[1]);
        (await ListAsync(admin, $"/api/branches?search={common}&pageSize=2&page=3")).Should().Equal(ids[4]);
        (await admin.GetFromJsonAsync<JsonElement>($"/api/branches?search={common}&pageSize=2"))
            .GetProperty("total").GetInt32().Should().Be(5);
        (await ListAsync(admin, $"/api/branches?search={common}%25")).Should().HaveCount(5, "% is a normal character");
        (await ListAsync(admin, $"/api/branches?search={common[..6]}%25{common[8..]}")).Should().BeEmpty("% is not a wildcard");
    }

    [Fact]
    public async Task Employee_MustFitDepartmentAndManager()
    {
        var admin = await AdminAsync();
        var input = await NewInputAsync(admin, "/api/employees");
        var otherBranch = await CreateAsync(admin, "/api/branches");

        input["branchId"] = otherBranch;
        (await SendAsync(admin, HttpMethod.Post, "/api/employees", input, HttpStatusCode.Conflict))
            .GetProperty("code").GetString().Should().Be("department_not_in_branch");

        input = await NewInputAsync(admin, "/api/employees");
        input["reportingManagerId"] = long.MaxValue;
        (await SendAsync(admin, HttpMethod.Post, "/api/employees", input, HttpStatusCode.Conflict))
            .GetProperty("code").GetString().Should().Be("unknown_reference");

        input["reportingManagerId"] = null;
        var created = await SendAsync(admin, HttpMethod.Post, "/api/employees", input, HttpStatusCode.Created);
        var id = created.GetProperty("id").GetInt64();
        input["reportingManagerId"] = id;
        input["rowVersion"] = created.GetProperty("rowVersion").GetString();
        (await SendAsync(admin, HttpMethod.Put, $"/api/employees/{id}", input, HttpStatusCode.Conflict))
            .GetProperty("code").GetString().Should().Be("own_manager");
    }

    [Fact]
    public async Task Department_CannotMoveAwayFromItsEmployees()
    {
        var admin = await AdminAsync();
        var employee = await NewInputAsync(admin, "/api/employees");
        await SendAsync(admin, HttpMethod.Post, "/api/employees", employee, HttpStatusCode.Created);
        var path = $"/api/departments/{employee["departmentId"]}";
        var department = await admin.GetFromJsonAsync<JsonElement>(path);

        var problem = await SendAsync(admin, HttpMethod.Put, path, new()
        {
            ["code"] = department.GetProperty("code").GetString(),
            ["name"] = "Moved",
            ["branchId"] = await CreateAsync(admin, "/api/branches"),
            ["isActive"] = true,
            ["rowVersion"] = department.GetProperty("rowVersion").GetString(),
        }, HttpStatusCode.Conflict);

        problem.GetProperty("code").GetString().Should().Be("department_not_in_branch");
    }

    [Fact]
    public async Task BranchAdmin_WorksOnlyInsideTheBranch()
    {
        var admin = await AdminAsync();
        var mine = await NewInputAsync(admin, "/api/employees");
        var other = await NewInputAsync(admin, "/api/employees");
        var otherCreated = await SendAsync(admin, HttpMethod.Post, "/api/employees", other, HttpStatusCode.Created);
        var otherId = otherCreated.GetProperty("id").GetInt64();
        var (branchAdmin, _, _) = await SignInAsync(
            PermissionKeys.AdminMastersManage, ScopeType.Branch, (long)mine["branchId"]!);

        var created = await SendAsync(branchAdmin, HttpMethod.Post, "/api/employees", mine, HttpStatusCode.Created);
        (await ListAsync(branchAdmin, "/api/employees")).Should().Equal(created.GetProperty("id").GetInt64());
        (await ListAsync(branchAdmin, "/api/branches")).Should().Equal((long)mine["branchId"]!);
        (await branchAdmin.GetAsync($"/api/employees/{otherId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        other["rowVersion"] = otherCreated.GetProperty("rowVersion").GetString();
        await SendAsync(branchAdmin, HttpMethod.Put, $"/api/employees/{otherId}", other, HttpStatusCode.NotFound);

        // Moving an employee out, or adding one elsewhere, is refused and nothing is saved.
        mine["branchId"] = other["branchId"];
        mine["departmentId"] = other["departmentId"];
        mine["rowVersion"] = created.GetProperty("rowVersion").GetString();
        var move = await SendAsync(
            branchAdmin, HttpMethod.Put, $"/api/employees/{created.GetProperty("id").GetInt64()}", mine, HttpStatusCode.Conflict);
        move.GetProperty("code").GetString().Should().Be("outside_your_scope");
        (await ListAsync(branchAdmin, "/api/employees")).Should().HaveCount(1);

        await SendAsync(
            branchAdmin, HttpMethod.Post, "/api/branches", await NewInputAsync(admin, "/api/branches"), HttpStatusCode.Conflict);
        await SendAsync(
            branchAdmin, HttpMethod.Post, "/api/vendors", await NewInputAsync(admin, "/api/vendors"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task VendorBankDetails_AreOnlyForTheBankPermission()
    {
        var admin = await AdminAsync();
        var (finance, _, _) = await SignInAsync(PermissionKeys.VendorBankManage);
        var vendorInput = await NewInputAsync(admin, "/api/vendors");
        var vendor = (await SendAsync(admin, HttpMethod.Post, "/api/vendors", vendorInput, HttpStatusCode.Created))
            .GetProperty("id").GetInt64();
        var path = $"/api/vendors/{vendor}/bank";
        var bank = new Dictionary<string, object?>
        {
            ["bankName"] = "Test Bank", ["accountName"] = "Test Garage", ["iban"] = "SA03 8000 0000 6080 1016 7519",
        };

        (await admin.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await SendAsync(admin, HttpMethod.Put, path, bank, HttpStatusCode.Forbidden);

        (await finance.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var saved = await SendAsync(finance, HttpMethod.Put, path, bank, HttpStatusCode.OK);
        saved.GetProperty("iban").GetString().Should().Be(Iban);
        await SendAsync(finance, HttpMethod.Put, path, bank, HttpStatusCode.Conflict); // Without the version.
        bank["rowVersion"] = saved.GetProperty("rowVersion").GetString();
        bank["iban"] = "SA0380000000608010167518";
        (await SendAsync(finance, HttpMethod.Put, path, bank, HttpStatusCode.Conflict))
            .GetProperty("code").GetString().Should().Be("invalid_iban");

        (await admin.GetStringAsync($"/api/vendors/{vendor}")).Should().NotContain(Iban).And.NotContain("Test Bank");
        (await ListAsync(finance, $"/api/vendors?search={vendorInput["code"]}")).Should().Equal(vendor);
        await SendAsync(finance, HttpMethod.Post, "/api/vendors", vendorInput, HttpStatusCode.Forbidden);
        (await finance.GetAsync($"/api/vendors/{long.MaxValue}/bank")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PickLists_ShowActiveRecordsThatFit()
    {
        var admin = await AdminAsync();
        var employee = await NewInputAsync(admin, "/api/employees");
        await SendAsync(admin, HttpMethod.Post, "/api/employees", employee, HttpStatusCode.Created);
        var department = (long)employee["departmentId"]!;
        var otherBranch = await CreateAsync(admin, "/api/branches");
        var (nobody, _, _) = await SignInAsync(PermissionKeys.ExpenseCreate);

        (await PickAsync(nobody, $"departments?branchId={employee["branchId"]}")).Should().Contain(department);
        (await PickAsync(nobody, $"departments?branchId={otherBranch}")).Should().NotContain(department);
        (await PickAsync(admin, $"employees?search={employee["employeeNo"]}")).Should().HaveCount(1);
        (await nobody.GetAsync("/api/pick-lists/employees")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Session_TellsThePermissionsForTheMenu()
    {
        var admin = await AdminAsync();

        (await admin.GetFromJsonAsync<JsonElement>("/api/auth/session")).GetProperty("permissions")
            .EnumerateArray().Select(p => p.GetString()).Should().Equal(PermissionKeys.AdminMastersManage);
    }

    private static async Task<Dictionary<string, object?>> NewInputAsync(HttpClient admin, string path)
    {
        var code = SharedApi.NewCode();
        switch (path)
        {
            case "/api/branches":
                return new() { ["code"] = code, ["name"] = "Riyadh", ["phone"] = "+966 11 000 0000", ["isActive"] = true };
            case "/api/departments":
                return new()
                {
                    ["code"] = code, ["name"] = "Workshop", ["isActive"] = true,
                    ["branchId"] = await CreateAsync(admin, "/api/branches"),
                };
            case "/api/vendors":
                return new()
                {
                    ["code"] = code, ["name"] = "Test Garage", ["type"] = "Workshop",
                    ["vatNumber"] = "300000000000003", ["isActive"] = true,
                };
            default:
                var department = await NewInputAsync(admin, "/api/departments");
                var created = await SendAsync(admin, HttpMethod.Post, "/api/departments", department, HttpStatusCode.Created);
                return new()
                {
                    ["employeeNo"] = code, ["name"] = "Test Driver", ["branchId"] = department["branchId"],
                    ["departmentId"] = created.GetProperty("id").GetInt64(), ["jobTitle"] = "Driver",
                    ["mobile"] = "+966500000000", ["employmentStatus"] = "Active", ["whatsAppOptIn"] = true,
                };
        }
    }

    private static async Task<long> CreateAsync(HttpClient admin, string path) =>
        (await SendAsync(admin, HttpMethod.Post, path, await NewInputAsync(admin, path), HttpStatusCode.Created))
        .GetProperty("id").GetInt64();

    private static async Task<JsonElement> SendAsync(
        HttpClient client, HttpMethod method, string path, Dictionary<string, object?> input, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(input) };
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return body == "" ? default : JsonDocument.Parse(body).RootElement;
    }

    private static async Task<long[]> ListAsync(HttpClient client, string path) =>
        Ids((await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("items"));

    private static async Task<long[]> PickAsync(HttpClient client, string list) =>
        Ids(await client.GetFromJsonAsync<JsonElement>($"/api/pick-lists/{list}"));

    private static long[] Ids(JsonElement items) =>
        [.. items.EnumerateArray().Select(i => i.GetProperty("id").GetInt64())];
}
