using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Audit;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Approve, reject, send back and ask (task 3.3).</summary>
public sealed partial class ExpenseRequestTests
{
    [Fact]
    public async Task EveryStepApproves_ThenTheRequestIsApproved_AndTheHistoryIsKept()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var (manager, finance) = (await SignInAsync(person.ManagerUserId), await SignInAsync(financeId));
        var id = await SendAsync(person, 500.01m);
        var steps = await RouteAsync(id);

        // The second level sees the request, but cannot decide before the first one.
        (await ViewAsync(finance, id)).GetProperty("stepId").ValueKind.Should().Be(JsonValueKind.Null);
        foreach (var step in steps)
        {
            (await RefusedAsync(await DecideAsync(finance, id, step.Id, "Approve"))).Code
                .Should().Be("not_waiting_for_you");
        }

        var waiting = await ViewAsync(manager, id);
        waiting.GetProperty("stepId").GetInt64().Should().Be(steps[0].Id);
        waiting.GetProperty("status").GetString().Should().Be("Submitted");
        waiting.GetProperty("steps")[0].GetProperty("approvers")[0].GetString().Should().Be("Manager");
        var first = await DecidedAsync(manager, id, "Approve", "  ");
        first.GetProperty("status").GetString().Should().Be("PendingApproval");
        first.GetProperty("stepId").ValueKind.Should().Be(JsonValueKind.Null);
        (await DecidedAsync(finance, id, "Approve", " Fine ")).GetProperty("status").GetString()
            .Should().Be("Approved");
        (await RefusedAsync(await DecideAsync(finance, id, steps[1].Id, "Reject", "Too late"))).Code
            .Should().Be("not_waiting_for_you");

        (await RouteAsync(id)).Should().OnlyContain(s => s.State == ApprovalStepState.Approved);
        await using var db = database.CreateContext();
        var history = await db.Set<ApprovalHistory>().Where(h => h.RequestId == id).OrderBy(h => h.Id).ToListAsync();
        history.Select(h => (h.StepOrder, h.ActorUserId, h.FromStatus, h.ToStatus, h.Remarks)).Should().Equal(
            (1, person.ManagerUserId, RequestStatus.Submitted, RequestStatus.PendingApproval, null),
            (2, financeId, RequestStatus.PendingApproval, RequestStatus.Approved, "Fine"));
        history.Should().OnlyContain(h => h.OnBehalfOfUserId == null && h.Action == ApprovalAction.Approve);
        var ids = history.Select(h => (long?)h.Id).ToList();
        (await db.Set<AuditLog>().CountAsync(l => l.EntityType == nameof(ApprovalHistory) && ids.Contains(l.EntityId)))
            .Should().Be(2);

        // The employee sees what was decided and by whom.
        var own = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}");
        own.GetProperty("status").GetString().Should().Be("Approved");
        own.GetProperty("decisions").EnumerateArray().Select(d => d.GetProperty("remarks").GetString())
            .Should().Equal(null, "Fine");
        own.GetProperty("decisions")[0].GetProperty("by").GetString().Should().Be("Manager");
    }

    [Theory]
    [InlineData("Reject", "Rejected")]
    [InlineData("RequestCorrection", "CorrectionRequired")]
    public async Task RejectAndSendBack_NeedAReason_AndStopTheApproval(string action, string status)
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();
        foreach (var empty in new[] { null, "", "   " })
        {
            (await RefusedAsync(await DecideAsync(manager, id, step.Id, action, empty)))
                .Should().Be(("reason_needed", "remarks"));
        }

        (await DecidedAsync(manager, id, action, "The photo is not readable")).GetProperty("status").GetString()
            .Should().Be(status);

        (await RefusedAsync(await DecideAsync(manager, id, step.Id, "Approve"))).Code.Should().Be("not_waiting_for_you");
        var own = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}");
        own.GetProperty("status").GetString().Should().Be(status);
        own.GetProperty("decisions")[0].GetProperty("remarks").GetString().Should().Be("The photo is not readable");
        if (action == "Reject")
        {
            (await RefusedAsync(await person.Client.PutAsJsonAsync($"{Url}/{id}", Input(person, own)))).Code
                .Should().Be("not_draft");
        }
    }

    [Fact]
    public async Task Question_NeedsAText_AndKeepsTheRequestAtItsStep()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();
        (await RefusedAsync(await DecideAsync(manager, id, step.Id, "RequestInformation"))).Code
            .Should().Be("reason_needed");

        var asked = await DecidedAsync(manager, id, "RequestInformation", "Which trip was this?");

        asked.GetProperty("status").GetString().Should().Be("Submitted");
        asked.GetProperty("stepId").GetInt64().Should().Be(step.Id);
        (await DecidedAsync(manager, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Fact]
    public async Task TwoApproversOfOneStep_OnlyTheFirstCounts()
    {
        var person = await CreatePersonAsync();
        var (one, two) = (await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId),
            await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId));
        // One of them also approves the next level: a late click must not count for that.
        await AssignStarterAsync(two, "General Manager", ScopeType.Branch, person.BranchId);
        var id = await SendAsync(person, 2000.01m);
        await DecidedAsync(await SignInAsync(person.ManagerUserId), id, "Approve");
        var steps = await RouteAsync(id);
        var clients = new[] { await SignInAsync(one), await SignInAsync(two) };

        var answers = await Task.WhenAll(clients.Select(c => DecideAsync(c, id, steps[1].Id, "Approve")));

        answers.Select(a => a.StatusCode).Should().BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        (await RouteAsync(id)).Select(s => s.State).Should().Equal(
            ApprovalStepState.Approved, ApprovalStepState.Approved, ApprovalStepState.Active);
        await using var db = database.CreateContext();
        (await db.Set<ApprovalHistory>().CountAsync(h => h.RequestId == id)).Should().Be(2);
    }

    [Fact]
    public async Task OnlySomeoneOfTheRoute_WhoMayStillApprove_ReachesTheRequest()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();
        var (stranger, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.ExpenseApprove], ScopeType.All, null, SharedApi.LongAgo);
        await ExpectAsync(stranger, HttpStatusCode.NotFound);
        await ExpectAsync(person.Client, HttpStatusCode.Forbidden);

        // The requester never decides, whatever the roles or backups say.
        await shared.AssignAsync(
            person.UserId, [PermissionKeys.ExpenseApprove], ScopeType.All, null, SharedApi.LongAgo);
        await BackupAsync(person.ManagerUserId, person.UserId);
        await ExpectAsync(person.Client, HttpStatusCode.NotFound);

        // Another place, or no permission any more.
        var manager = await SignInAsync(person.ManagerUserId);
        await using var db = database.CreateContext();
        await db.UserRoleAssignments.Where(a => a.UserId == person.ManagerUserId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.EndedAt, DateTime.UtcNow));
        await ExpectAsync(manager, HttpStatusCode.Forbidden);
        await shared.AssignAsync(person.ManagerUserId, [PermissionKeys.ExpenseApprove], ScopeType.Branch,
            (await CreatePersonAsync()).BranchId, SharedApi.LongAgo);
        await ExpectAsync(manager, HttpStatusCode.NotFound);
        (await db.Set<ApprovalHistory>().AnyAsync(h => h.RequestId == id)).Should().BeFalse();

        async Task ExpectAsync(HttpClient client, HttpStatusCode code)
        {
            (await client.GetAsync($"/api/approvals/{id}")).StatusCode.Should().Be(code);
            (await DecideAsync(client, id, step.Id, "Approve")).StatusCode.Should().Be(code);
        }
    }

    [Fact]
    public async Task Backup_DecidesDuringTheLeave_AndTheHistorySaysForWhom()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();
        var early = await StarterRoleAsync("Approver", ScopeType.Branch, person.BranchId);
        await BackupAsync(person.ManagerUserId, early, from: Today.AddDays(2));
        (await DecideAsync(await SignInAsync(early), id, step.Id, "Approve")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        var backup = await StarterRoleAsync("Approver", ScopeType.Branch, person.BranchId);
        await BackupAsync(person.ManagerUserId, backup);
        var decided = await DecidedAsync(await SignInAsync(backup), id, "Approve");

        decided.GetProperty("status").GetString().Should().Be("Approved");
        decided.GetProperty("decisions")[0].GetProperty("onBehalfOf").GetString().Should().Be("Manager");
        await using var db = database.CreateContext();
        var row = await db.Set<ApprovalHistory>().SingleAsync(h => h.RequestId == id);
        (row.ActorUserId, row.OnBehalfOfUserId).Should().Be((backup, person.ManagerUserId));
    }

    [Fact]
    public async Task EmployeeWhoMoves_LeavesTheRequestWithItsApprovers()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var other = await CreatePersonAsync();
        await using var db = database.CreateContext();
        await db.Set<Employee>().Where(e => e.Id == person.EmployeeId).ExecuteUpdateAsync(u => u
            .SetProperty(e => e.BranchId, other.BranchId).SetProperty(e => e.DepartmentId, other.DepartmentId));

        (await DecidedAsync(await SignInAsync(person.ManagerUserId), id, "Approve")).GetProperty("status").GetString()
            .Should().Be("Approved");
    }

    [Fact]
    public async Task History_CannotBeChangedOrDeleted()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        await DecidedAsync(await SignInAsync(person.ManagerUserId), id, "Reject", "Private trip");
        await using var db = database.CreateContext();

        foreach (var change in new Func<Task>[]
        {
            () => db.Database.ExecuteSqlAsync($"UPDATE ApprovalHistory SET Remarks = 'x' WHERE RequestId = {id}"),
            () => db.Database.ExecuteSqlAsync($"DELETE FROM ApprovalHistory WHERE RequestId = {id}"),
        })
        {
            (await change.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(51002);
        }
    }

    [Fact]
    public async Task IncompleteDecision_IsRefused()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        var stepId = (await RouteAsync(id)).Single().Id;

        foreach (var input in new object[]
        {
            new { action = "Approve" }, new { stepId }, new { stepId, action = "Pay" }, new { stepId, action = 9 },
            new { stepId, action = "Reject", remarks = new string('x', 1001) },
        })
        {
            (await manager.PostAsJsonAsync($"/api/approvals/{id}/decisions", input)).StatusCode
                .Should().Be(HttpStatusCode.BadRequest);
        }
    }

    private async Task BackupAsync(long userId, long backupUserId, DateOnly? from = null)
    {
        await using var db = database.CreateContext();
        db.Add(new ApproverBackup { UserId = userId, BackupUserId = backupUserId, ValidFrom = from ?? Today });
        await db.SaveChangesAsync();
    }

    private async Task<HttpClient> SignInAsync(long userId)
    {
        await using var db = database.CreateContext();
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync();
        var client = shared.CreateClient();
        (await SharedApi.LoginAsync(client, email)).StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    private static Task<JsonElement> ViewAsync(HttpClient client, long id) =>
        client.GetFromJsonAsync<JsonElement>($"/api/approvals/{id}");

    private static Task<HttpResponseMessage> DecideAsync(
        HttpClient client, long id, long stepId, string action, string? remarks = null) =>
        client.PostAsJsonAsync($"/api/approvals/{id}/decisions", new { stepId, action, remarks });

    /// <summary>Decides the step that waits for this user.</summary>
    private static async Task<JsonElement> DecidedAsync(
        HttpClient client, long id, string action, string? remarks = null)
    {
        var stepId = (await ViewAsync(client, id)).GetProperty("stepId").GetInt64();
        var response = await DecideAsync(client, id, stepId, action, remarks);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
