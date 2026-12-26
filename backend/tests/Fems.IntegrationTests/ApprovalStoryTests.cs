using System.Net;
using System.Net.Http.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Whole ways through the approval, with the example route of BRD 7.1 (task 3.8).</summary>
public sealed partial class ExpenseRequestTests
{
    [Theory]
    [InlineData("2000.00", 2)]
    [InlineData("2000.01", 3)]
    [InlineData("5000.00", 3)]
    [InlineData("5000.01", 4)]
    public async Task EveryLevel_DecidesInTurn_AndTheLastOneApproves(string amount, int levels)
    {
        var person = await CreatePersonAsync();
        var clients = new List<HttpClient> { await SignInAsync(person.ManagerUserId) };
        foreach (var role in new[] { "Finance Manager", "General Manager", "Authorized Executive" })
        {
            clients.Add(await SignInAsync(await StarterRoleAsync(role, ScopeType.Branch, person.BranchId)));
        }

        var id = await SendAsync(person, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));
        var steps = await RouteAsync(id);
        steps.Should().HaveCount(levels);

        for (var level = 0; level < levels; level++)
        {
            for (var other = 0; other < clients.Count; other++)
            {
                Ids(await WaitingAsync(clients[other])).Should().Equal(other == level ? [id] : []);
                if (other == level) continue;

                // Nobody goes first, twice, or without a part in the route.
                var refused = await DecideAsync(clients[other], id, steps[level].Id, "Approve");
                refused.StatusCode.Should().Be(other < levels ? HttpStatusCode.Conflict : HttpStatusCode.NotFound);
            }

            (await DecidedAsync(clients[level], id, "Approve")).GetProperty("status").GetString()
                .Should().Be(level == levels - 1 ? "Approved" : "PendingApproval");
        }

        (await RefusedAsync(await DecideAsync(clients[levels - 1], id, steps[^1].Id, "Reject", "Too late"))).Code
            .Should().Be("not_waiting_for_you");
        (await OwnAsync(person, id)).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Fact]
    public async Task ApproverWhoLeft_IsReplacedByABackupOfTheAdmin()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        await using (var db = database.CreateContext())
        {
            await db.Users.Where(u => u.Id == person.ManagerUserId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.IsActive, false));
        }

        (await manager.GetAsync(Approvals)).IsSuccessStatusCode.Should().BeFalse();

        var other = await StarterRoleAsync("Approver", ScopeType.Branch, person.BranchId);
        var (admin, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage], ScopeType.All, null, SharedApi.LongAgo);
        (await admin.PostAsJsonAsync($"/api/users/{person.ManagerUserId}/backups",
            new { backupUserId = other, validFrom = Today })).IsSuccessStatusCode.Should().BeTrue();

        var backup = await SignInAsync(other);
        Ids(await WaitingAsync(backup)).Should().Equal(id);
        (await DecidedAsync(backup, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Fact]
    public async Task Advance_GoesThroughTheSameApproval()
    {
        var person = await CreatePersonAsync();
        var id = 0L;
        await WithAdvanceRulesAsync("500", "30", async () =>
        {
            var draft = await CreateAsync(person, AdvanceInput(person));
            id = draft.GetProperty("id").GetInt64();
            (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        });
        var manager = await SignInAsync(person.ManagerUserId);

        var seen = (await WaitingAsync(manager)).Should().ContainSingle().Subject;
        seen.GetProperty("requestType").GetString().Should().Be("Advance");
        seen.GetProperty("isInvoiceException").GetBoolean().Should().BeFalse();

        await DecidedAsync(manager, id, "RequestCorrection", "Less, please");
        await WithAdvanceRulesAsync("500", "30", async () =>
        {
            var own = await OwnAsync(person, id);
            var input = AdvanceInput(person);
            input["rowVersion"] = Version(own);
            input["totalAmount"] = 50m;
            (await SubmitAsync(person, id, await UpdateAsync(person, id, input))).StatusCode.Should().Be(HttpStatusCode.OK);
        });
        (await DecidedAsync(manager, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
        (await RouteAsync(id, 2)).Should().ContainSingle().Which.State.Should().Be(ApprovalStepState.Approved);
    }
}
