using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Expenses;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>What the approver screens show (task 3.7).</summary>
public sealed partial class ExpenseRequestTests
{
    private const string Approvals = "/api/approvals";

    [Fact]
    public async Task WaitingList_HasOnlyWhatThisUserDecidesNow_OldestFirst()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var (manager, finance) = (await SignInAsync(person.ManagerUserId), await SignInAsync(financeId));
        var first = await SendAsync(person, 500.01m);
        var second = await SendWithoutReceiptAsync(person, 100m);
        await CreateAsync(person, Input(person));

        var waiting = await WaitingAsync(manager);
        Ids(waiting).Should().Equal(first, second);
        waiting[0].GetProperty("requester").GetString().Should().Be("Driver");
        waiting[0].GetProperty("totalAmount").GetDecimal().Should().Be(500.01m);
        waiting[1].GetProperty("isInvoiceException").GetBoolean().Should().BeTrue();
        (await WaitingAsync(finance)).Should().BeEmpty();

        await DecidedAsync(manager, first, "Approve");
        await DecidedAsync(manager, second, "RequestInformation", "Which one?");

        Ids(await WaitingAsync(finance)).Should().Equal(first);
        var asked = (await WaitingAsync(manager)).Should().ContainSingle().Subject;
        asked.GetProperty("waitsForAnswer").GetBoolean().Should().BeTrue();
        await AnswerAsync(person.Client, second, "This one");
        (await WaitingAsync(manager))[0].GetProperty("waitsForAnswer").GetBoolean().Should().BeFalse();
        await DecidedAsync(manager, second, "RequestCorrection", "Add the date");
        (await WaitingAsync(manager)).Should().BeEmpty();
        (await person.Client.GetAsync(Approvals)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task WaitingList_IsForABackupToo_ButNeverForTheRequesterOrAnotherPlace()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var backupId = await StarterRoleAsync("Approver", ScopeType.Branch, person.BranchId);
        var backup = await SignInAsync(backupId);
        (await WaitingAsync(backup)).Should().BeEmpty();
        await BackupAsync(person.ManagerUserId, backupId);
        Ids(await WaitingAsync(backup)).Should().Equal(id);

        await AssignStarterAsync(person.UserId, "Approver", ScopeType.All, null);
        await BackupAsync(person.ManagerUserId, person.UserId);
        (await WaitingAsync(person.Client)).Should().BeEmpty();

        var elsewhere = await StarterRoleAsync(
            "Approver", ScopeType.Branch, (await CreatePersonAsync()).BranchId);
        await BackupAsync(person.ManagerUserId, elsewhere);
        (await WaitingAsync(await SignInAsync(elsewhere))).Should().BeEmpty();
    }

    [Fact]
    public async Task DecidedList_KeepsWhatTheUserDecided_WithTheLastDecision_InPages()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var ids = new List<long>();
        for (var i = 0; i < 21; i++) ids.Add(await SendAsync(person, 100m + i));
        await DecidedAsync(manager, ids[0], "RequestInformation", "Why?");
        foreach (var id in ids) await DecidedAsync(manager, id, "Approve");

        var page = await DecidedListAsync(manager, 1);

        page.GetProperty("total").GetInt32().Should().Be(21);
        Ids([.. page.GetProperty("items").EnumerateArray()]).Should().Equal(ids.AsEnumerable().Reverse().Take(20));
        var last = (await DecidedListAsync(manager, 2)).GetProperty("items").EnumerateArray().Single();
        last.GetProperty("requestId").GetInt64().Should().Be(ids[0]);
        last.GetProperty("myAction").GetString().Should().Be("Approve");
        last.GetProperty("status").GetString().Should().Be("Approved");
        (await manager.GetAsync($"{Approvals}/decided?page=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Detail_ShowsWhatWasSent_NotACorrectionInProgress()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 230m);
        var sent = await ViewAsync(manager, id);
        sent.GetProperty("content").GetProperty("totalAmount").GetDecimal().Should().Be(230m);
        sent.GetProperty("content").GetProperty("vatAmount").GetDecimal().Should().Be(30m);
        sent.GetProperty("content").GetProperty("vehicle").GetProperty("name").GetString()
            .Should().EndWith("· Toyota Hilux");
        var receipt = sent.GetProperty("attachments")[0].GetProperty("id").GetInt64();
        await DecidedAsync(manager, id, "RequestCorrection", "Wrong amount");

        var input = Input(person, await OwnAsync(person, id));
        input["totalAmount"] = 99m;
        await UpdateAsync(person, id, input);
        (await person.Client.PostAsync($"{Url}/{id}/attachments/{receipt}/remove", null)).StatusCode
            .Should().Be(HttpStatusCode.OK);
        var added = (await AttachAsync(person, id, "Invoice")).GetProperty("attachments")[0].GetProperty("id").GetInt64();

        var during = await ViewAsync(manager, id);
        during.GetProperty("content").GetProperty("totalAmount").GetDecimal().Should().Be(230m);
        during.GetProperty("attachments").EnumerateArray().Select(a => a.GetProperty("id").GetInt64())
            .Should().Equal(receipt);
        (await DecidedListAsync(manager, 1)).GetProperty("items")[0].GetProperty("totalAmount").GetDecimal()
            .Should().Be(230m);
        (await manager.GetAsync($"{Approvals}/{id}/attachments/{added}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await SubmitAsync(person, id, await OwnAsync(person, id))).StatusCode.Should().Be(HttpStatusCode.OK);
        var after = await ViewAsync(manager, id);
        after.GetProperty("content").GetProperty("totalAmount").GetDecimal().Should().Be(99m);
        after.GetProperty("attachments")[0].GetProperty("id").GetInt64().Should().Be(added);
        after.GetProperty("earlierVersions").EnumerateArray().Single().GetProperty("totalAmount").GetDecimal()
            .Should().Be(230m);
    }

    [Fact]
    public async Task Receipt_OpensForTheApproverOnly_AndIsLogged()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var manager = await SignInAsync(person.ManagerUserId);
        var file = (await ViewAsync(manager, id)).GetProperty("attachments")[0].GetProperty("id").GetInt64();
        var url = $"{Approvals}/{id}/attachments/{file}";

        var opened = await manager.GetAsync(url);

        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        (await opened.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);
        opened.Headers.CacheControl!.NoStore.Should().BeTrue();
        await using var db = database.CreateContext();
        (await db.Set<AuditLog>().CountAsync(l => l.EntityType == nameof(ExpenseAttachment) && l.EntityId == file
            && l.Action == AuditAction.Opened && l.UserId == person.ManagerUserId)).Should().Be(1);
        var stranger = await SignInAsync(await StarterRoleAsync("Approver", ScopeType.All, null));
        (await stranger.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var other = await SendAsync(person, 101m);
        (await manager.GetAsync($"{Approvals}/{other}/attachments/{file}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SameReceipt_IsNamedToTheApprover_WithoutThePerson()
    {
        var one = await CreatePersonAsync();
        var two = await CreatePersonAsync();
        var number = Guid.NewGuid().ToString("N")[..12];
        var ids = new List<long>();
        foreach (var person in new[] { one, two })
        {
            var input = Input(person);
            input["invoiceNumber"] = number;
            var id = (await CreateAsync(person, input)).GetProperty("id").GetInt64();
            var bill = Pdf.Concat(Guid.NewGuid().ToByteArray()).ToArray();
            var draft = await (await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Invoice", bill))
                .Content.ReadFromJsonAsync<JsonElement>();
            (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
            ids.Add(id);
        }

        var seen = await ViewAsync(await SignInAsync(two.ManagerUserId), ids[1]);

        seen.GetProperty("duplicateSuspected").GetBoolean().Should().BeTrue();
        var same = seen.GetProperty("sameReceipts").EnumerateArray().Should().ContainSingle().Subject;
        same.GetProperty("requestNo").GetString()
            .Should().Be((await OwnAsync(one, ids[0])).GetProperty("requestNo").GetString());
        same.EnumerateObject().Select(p => p.Name).Should()
            .BeEquivalentTo("requestNo", "status", "expenseDate", "totalAmount");
        (await two.Client.GetStringAsync($"{Url}/{ids[1]}")).Should().NotContain("sameReceipts");
    }

    private static async Task<List<JsonElement>> WaitingAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<JsonElement>>(Approvals))!;

    private static Task<JsonElement> DecidedListAsync(HttpClient client, int page) =>
        client.GetFromJsonAsync<JsonElement>($"{Approvals}/decided?page={page}");

    private static List<long> Ids(IEnumerable<JsonElement> items) =>
        [.. items.Select(i => i.GetProperty("requestId").GetInt64())];
}
