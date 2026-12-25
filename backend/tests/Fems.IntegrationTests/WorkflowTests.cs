using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Approval workflows the admin builds (task 3.1).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class WorkflowTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string Url = "/api/approval-workflows";
    private static int priority = 1000;

    [Fact]
    public async Task NewDatabase_HasTheExampleThresholdsOfTheSpec()
    {
        var admin = await AdminAsync();

        var list = await admin.GetFromJsonAsync<JsonElement>(Url);

        var standard = list.EnumerateArray().Single(w => w.GetProperty("name").GetString() == "Standard approval");
        var steps = standard.GetProperty("steps").EnumerateArray().ToList();
        steps.Select(s => s.GetProperty("approverType").GetString())
            .Should().Equal("DepartmentManager", "Role", "Role", "Role");
        steps.Skip(1).Select(s => s.GetProperty("minAmount").GetDecimal()).Should().Equal(500m, 2000m, 5000m);
    }

    [Fact]
    public async Task Change_MakesANewVersion_AndKeepsTheOldOne()
    {
        var admin = await AdminAsync();
        var next = NextPriority();
        var first = await CreateAsync(admin, Input(next));
        var id = first.GetProperty("id").GetInt64();

        var response = await admin.PutAsJsonAsync($"{Url}/{id}",
            Input(next, name: first.GetProperty("name").GetString(), steps: [Manager(), Manager(above: 100)],
                rowVersion: first.GetProperty("rowVersion").GetString()));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var second = await response.Content.ReadFromJsonAsync<JsonElement>();
        second.GetProperty("version").GetInt32().Should().Be(2);
        second.GetProperty("id").GetInt64().Should().NotBe(id);
        await using var db = database.CreateContext();
        var old = await db.Set<ApprovalWorkflow>().Include(w => w.Steps).SingleAsync(w => w.Id == id);
        old.IsCurrent.Should().BeFalse();
        old.Steps.Should().HaveCount(1);
        (await admin.GetFromJsonAsync<JsonElement>(Url)).EnumerateArray().Select(w => w.GetProperty("id").GetInt64())
            .Should().NotContain(id);

        // The old version cannot be changed any more.
        (await RefusedAsync(await admin.PutAsJsonAsync($"{Url}/{id}",
            Input(next, rowVersion: first.GetProperty("rowVersion").GetString())))).Should().Be("changed_by_someone_else");
    }

    [Fact]
    public async Task WrongWorkflow_IsRefused()
    {
        var admin = await AdminAsync();
        var taken = NextPriority();
        await CreateAsync(admin, Input(taken));

        foreach (var (input, code) in new (object, string)[]
        {
            (Input(NextPriority(), steps: []), "step_for_every_amount"),
            (Input(NextPriority(), steps: [Manager(above: 10)]), "step_for_every_amount"),
            (Input(NextPriority(), steps: [Manager(), Manager(above: -1)]), "amount_range_wrong"),
            (Input(NextPriority(), rules: []), "rule_needed"),
            (Input(NextPriority(), rules: [new { priority = NextPriority(), minAmount = 100, maxAmount = 100 }]),
                "amount_range_wrong"),
            (Input(NextPriority(), steps: [new { approverType = "Role", roleId = 999999, scopeRule = "Any" }]),
                "approver_missing"),
            (Input(NextPriority(), steps: [new { approverType = "SpecificUser", scopeRule = "Any" }]),
                "approver_missing"),
            (Input(taken), "priority_taken"),
        })
        {
            (await RefusedAsync(await admin.PostAsJsonAsync(Url, input))).Should().Be(code);
        }
    }

    [Fact]
    public async Task OnlyAnAdminForTheWholeCompany_SeesAndChangesWorkflows()
    {
        var (stranger, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.ExpenseApprove], ScopeType.All, null, SharedApi.LongAgo);
        var (ownOnly, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminWorkflowsManage], ScopeType.Own, null, SharedApi.LongAgo);

        foreach (var client in new[] { stranger, ownOnly })
        {
            (await client.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await client.GetAsync($"{Url}/choices")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await client.PostAsJsonAsync(Url, Input(NextPriority()))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    private static int NextPriority() => Interlocked.Increment(ref priority);

    private static object Manager(decimal? above = null) =>
        new { approverType = "DepartmentManager", scopeRule = "Any", minAmount = above };

    private static object Input(
        int rulePriority, string? name = null, object[]? steps = null, object[]? rules = null,
        string? rowVersion = null) => new
    {
        name = name ?? $"Route {Guid.NewGuid():N}",
        isActive = true,
        rules = rules ?? [new { priority = rulePriority }],
        steps = steps ?? [Manager()],
        rowVersion,
    };

    private async Task<HttpClient> AdminAsync() => (await shared.SignInWithUserAsync(
        [PermissionKeys.AdminWorkflowsManage], ScopeType.All, null, SharedApi.LongAgo)).Item1;

    private static async Task<JsonElement> CreateAsync(HttpClient admin, object input)
    {
        var response = await admin.PostAsJsonAsync(Url, input);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string> RefusedAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;
    }
}
