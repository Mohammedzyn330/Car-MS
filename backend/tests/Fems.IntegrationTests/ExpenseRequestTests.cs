using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Application.Settings;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Settings;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Expenses;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Drafts and their submission: reimbursement (task 2.2) and advance (task 2.3).</summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class ExpenseRequestTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string Url = "/api/expense-requests";
    private static readonly byte[] Pdf = [.. "%PDF-1.7 a receipt"u8];
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));

    private sealed record Person(
        HttpClient Client, long UserId, long EmployeeId, long VehicleId, long CategoryId, long BranchId,
        long DepartmentId, long ManagerUserId);

    [Fact]
    public async Task Draft_IsSavedWithAlmostNothing_AndOnlySubmittedWhenComplete()
    {
        var person = await CreatePersonAsync();
        var draft = await CreateAsync(person, new { hasVat = false });
        var id = draft.GetProperty("id").GetInt64();
        draft.GetProperty("status").GetString().Should().Be("Draft");

        (await RefusedAsync(await SubmitAsync(person, id, draft))).Should().Be(("needed_to_submit", "vehicleId"));

        draft = await UpdateAsync(person, id, Input(person, draft));
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Should().Be(("invoice_needed", "invoice"));

        draft = await AttachAsync(person, id, "Invoice");
        var submitted = await SubmitAsync(person, id, draft);
        submitted.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("status").GetString().Should().Be("Submitted");
        body.GetProperty("totalAmount").GetDecimal().Should().Be(230.50m);
        body.GetProperty("submittedAt").ValueKind.Should().Be(JsonValueKind.String);
    }

    [Fact]
    public async Task Vat_IsSplitByTheServer_AndKeptOnceSent()
    {
        var person = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        Amounts(draft).Should().Be((15m, 200.43m, 30.07m));

        var input = Input(person, draft);
        input["hasVat"] = false;
        input["vatAmount"] = 99m; // What the sender says about VAT is not listened to.
        draft = await UpdateAsync(person, id, input);
        Amounts(draft).Should().Be((null, 230.50m, 0m));

        draft = await UpdateAsync(person, id, Input(person, draft));
        await SetSettingAsync(SettingKeys.VatRate, "5");
        try
        {
            var sent = await (await SubmitAsync(person, id, draft)).Content.ReadFromJsonAsync<JsonElement>();
            Amounts(sent).Should().Be((5m, 219.52m, 10.98m)); // The rate of the day it is sent.

            await SetSettingAsync(SettingKeys.VatRate, "15");
            Amounts(await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}"))
                .Should().Be((5m, 219.52m, 10.98m));
        }
        finally
        {
            await SetSettingAsync(SettingKeys.VatRate, "15");
        }
    }

    private static (decimal? Rate, decimal? Taxable, decimal? Vat) Amounts(JsonElement request)
    {
        decimal? Read(string name) =>
            request.GetProperty(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDecimal() : null;
        return (Read("vatRate"), Read("taxableAmount"), Read("vatAmount"));
    }

    [Fact]
    public async Task SentRequest_GetsANumber_AndKeepsWhatWasSent()
    {
        var person = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        draft.GetProperty("requestNo").ValueKind.Should().Be(JsonValueKind.Null);

        var sent = await (await SubmitAsync(person, id, draft)).Content.ReadFromJsonAsync<JsonElement>();

        var number = sent.GetProperty("requestNo").GetString();
        number.Should().MatchRegex($"^REQ-{Today.Year}-[0-9]{{6}}$");
        await using var db = database.CreateContext();
        var version = await db.Set<ExpenseRequestVersion>().SingleAsync(v => v.RequestId == id);
        version.VersionNo.Should().Be(1);
        var content = JsonDocument.Parse(version.Content).RootElement;
        content.GetProperty("RequestNo").GetString().Should().Be(number);
        content.GetProperty("TotalAmount").GetDecimal().Should().Be(230.50m);
        content.GetProperty("Attachments").GetArrayLength().Should().Be(1);

        var category = await db.Set<ExpenseCategory>().SingleAsync(c => c.Id == person.CategoryId);
        var name = category.NameEn;
        content.GetProperty("CategoryPolicyVersion").GetInt32().Should().Be(category.PolicyVersion);
        category.NameEn = "Renamed later";
        await db.SaveChangesAsync();
        try
        {
            var later = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}");
            later.GetProperty("category").GetProperty("nameEn").GetString().Should().Be(name);
        }
        finally
        {
            category.NameEn = name; // The other tests share the categories.
            await db.SaveChangesAsync();
        }

        var change = () => db.Database.ExecuteSqlAsync(
            $"UPDATE ExpenseRequestVersions SET Content = '' WHERE Id = {version.Id}");
        await change.Should().ThrowAsync<Exception>().WithMessage("*cannot be changed*");
    }

    [Fact]
    public async Task RequestsSentAtTheSameTime_GetDifferentNumbers()
    {
        var people = new List<(Person Person, long Id, JsonElement Draft)>();
        for (var i = 0; i < 6; i++)
        {
            var person = await CreatePersonAsync();
            var (id, draft) = await CompleteDraftAsync(person);
            people.Add((person, id, draft));
        }

        var responses = await Task.WhenAll(people.Select(p => SubmitAsync(p.Person, p.Id, p.Draft)));

        var numbers = new List<string>();
        foreach (var response in responses)
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            numbers.Add(body.GetProperty("requestNo").GetString()!);
        }

        numbers.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Numbers_StartAtOneEachYear_AlsoWhenAskedTogether_AndARolledBackOneIsUsedAgain()
    {
        const int Year = 2099;
        await using (var clean = database.CreateContext())
        {
            await clean.Set<RequestNumberSequence>().Where(s => s.Year >= Year).ExecuteDeleteAsync();
        }

        async Task<string> TakeAsync(int year, bool keep)
        {
            await using var db = database.CreateContext();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var number = await RequestNumbers.NextAsync(db, year, DateTime.UtcNow, null, default);
            if (keep) await transaction.CommitAsync();
            return number;
        }

        var numbers = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => TakeAsync(Year, keep: true)));

        numbers.Should().BeEquivalentTo(Enumerable.Range(1, 8).Select(n => $"REQ-{Year}-{n:D6}"));
        (await TakeAsync(Year, keep: false)).Should().Be("REQ-2099-000009");
        (await TakeAsync(Year, keep: true)).Should().Be("REQ-2099-000009");
        (await TakeAsync(Year + 1, keep: true)).Should().Be("REQ-2100-000001");
    }

    [Fact]
    public async Task SameReceiptNumberOfASupplier_IsMarked_ButStillSent()
    {
        var supplier = $"Workshop {Guid.NewGuid():N}";

        (await SendReceiptAsync(supplier, "INV-١٢٣", NewFile())).Should().BeFalse();
        (await SendReceiptAsync(supplier.ToUpperInvariant(), "inv 123", NewFile())).Should().BeTrue();
        (await SendReceiptAsync(supplier, "INV-124", NewFile())).Should().BeFalse();
    }

    [Fact]
    public async Task SameReceiptNumberAndAmount_IsMarked_AlsoWhenASupplierIsMissing()
    {
        var (first, second) = (SharedApi.NewCode(), SharedApi.NewCode());

        (await SendReceiptAsync(null, first, NewFile())).Should().BeFalse();
        (await SendReceiptAsync(null, first, NewFile())).Should().BeTrue();
        (await SendReceiptAsync("Workshop", second, NewFile())).Should().BeFalse();
        (await SendReceiptAsync(null, second, NewFile())).Should().BeTrue();
    }

    [Fact]
    public async Task SameReceiptFile_IsMarked_WhoeverSendsIt()
    {
        var file = NewFile();

        (await SendReceiptAsync(null, null, file)).Should().BeFalse();
        (await SendReceiptAsync(null, null, file)).Should().BeTrue();
        (await SendReceiptAsync(null, null, NewFile())).Should().BeFalse();
    }

    private static byte[] NewFile() => [.. Pdf, .. Guid.NewGuid().ToByteArray()];

    /// <summary>Sends a request of a new employee and says whether it was marked as sent before.</summary>
    private async Task<bool> SendReceiptAsync(string? supplier, string? invoiceNumber, byte[] file)
    {
        var person = await CreatePersonAsync();
        var input = Input(person);
        input["supplierName"] = supplier;
        input["invoiceNumber"] = invoiceNumber;
        var id = (await CreateAsync(person, input)).GetProperty("id").GetInt64();
        var response = await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Invoice", file);
        var draft = await response.Content.ReadFromJsonAsync<JsonElement>();

        var sent = await SubmitAsync(person, id, draft);

        sent.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("duplicateSuspected").GetBoolean();
    }

    [Fact]
    public async Task SubmittedRequest_CannotBeChanged()
    {
        var person = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        var submitted = await (await SubmitAsync(person, id, draft)).Content.ReadFromJsonAsync<JsonElement>();
        var attachment = submitted.GetProperty("attachments")[0].GetProperty("id").GetInt64();

        foreach (var response in new[]
        {
            await person.Client.PutAsJsonAsync($"{Url}/{id}", Input(person, submitted)),
            await SubmitAsync(person, id, submitted),
            await person.Client.PostAsJsonAsync($"{Url}/{id}/delete", new { rowVersion = Version(submitted) }),
            await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Support"),
            await person.Client.PostAsync($"{Url}/{id}/attachments/{attachment}/remove", null),
        })
        {
            (await RefusedAsync(response)).Code.Should().Be("not_draft");
        }

        (await person.Client.GetAsync($"{Url}/{id}/attachments/{attachment}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("totalAmount", 0, "amount_wrong")]
    [InlineData("totalAmount", -5, "amount_wrong")]
    [InlineData("totalAmount", 1.005, "amount_wrong")]
    [InlineData("expenseDate", 1, "date_in_future")]
    public async Task Draft_RefusesAWrongValue(string field, double value, string code)
    {
        var person = await CreatePersonAsync();
        var input = Input(person);
        input[field] = field == "expenseDate" ? Today.AddDays((int)value) : (decimal)value;

        var response = await person.Client.PostAsJsonAsync(Url, input);

        (await RefusedAsync(response)).Should().Be((code, field));
    }

    [Fact]
    public async Task Vehicle_MustHaveBeenAssignedOnTheDayOfTheExpense()
    {
        var person = await CreatePersonAsync(from: Today.AddDays(-10), to: Today.AddDays(-5));
        var (id, draft) = await CompleteDraftAsync(person);
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Should().Be(("vehicle_not_authorized", "vehicleId"));

        var input = Input(person, draft);
        input["expenseDate"] = Today.AddDays(-7);
        draft = await UpdateAsync(person, id, input);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Vehicle_UnderMaintenance_IsAccepted_ButNotTheOtherStatuses()
    {
        foreach (var status in Enum.GetValues<VehicleStatus>())
        {
            var person = await CreatePersonAsync();
            var (id, draft) = await CompleteDraftAsync(person);
            await using var db = database.CreateContext();
            await db.Set<Vehicle>().Where(v => v.Id == person.VehicleId)
                .ExecuteUpdateAsync(u => u.SetProperty(v => v.Status, status));

            var response = await SubmitAsync(person, id, draft);

            if (status is VehicleStatus.Active or VehicleStatus.UnderMaintenance)
            {
                response.StatusCode.Should().Be(HttpStatusCode.OK, status.ToString());
            }
            else
            {
                (await RefusedAsync(response)).Should().Be(("vehicle_not_active", "vehicleId"), status.ToString());
            }
        }
    }

    [Fact]
    public async Task OpeningAReceipt_IsInTheActivityLog()
    {
        var person = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        var attachment = draft.GetProperty("attachments")[0].GetProperty("id").GetInt64();
        var url = $"{Url}/{id}/attachments/{attachment}";
        var stranger = await CreatePersonAsync();

        (await person.Client.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.OK);
        var sent = await (await SubmitAsync(person, id, draft)).Content.ReadFromJsonAsync<JsonElement>();
        (await person.Client.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.Client.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using var db = database.CreateContext();
        var userId = await db.Users.Where(u => u.EmployeeId == person.EmployeeId).Select(u => u.Id).SingleAsync();
        var rows = await db.Set<AuditLog>().Where(l => l.EntityType == "ExpenseAttachment" && l.EntityId == attachment
            && l.Action == AuditAction.Opened).OrderBy(l => l.Id).ToListAsync();
        rows.Should().HaveCount(2).And.OnlyContain(r => r.UserId == userId && r.CorrelationId != null
            && r.NewValues == "{\"FileId\":\"receipt.pdf\"}");
        rows.Select(r => r.EntityName).Should().Equal("receipt.pdf", sent.GetProperty("requestNo").GetString());
    }

    [Fact]
    public async Task Vehicle_OfSomeoneElseCannotEvenBeSaved_AndAnInactiveOneNotSubmitted()
    {
        var person = await CreatePersonAsync();
        var other = await CreatePersonAsync();
        var input = Input(person);
        input["vehicleId"] = other.VehicleId;
        (await RefusedAsync(await person.Client.PostAsJsonAsync(Url, input))).Code.Should().Be("vehicle_not_authorized");

        var (id, draft) = await CompleteDraftAsync(person);
        await using var db = database.CreateContext();
        await db.Set<Vehicle>().Where(v => v.Id == person.VehicleId)
            .ExecuteUpdateAsync(u => u.SetProperty(v => v.Status, VehicleStatus.Inactive));
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("vehicle_not_active");
    }

    [Fact]
    public async Task Supplier_IsNeededWhenTheCategorySaysSo()
    {
        var person = await CreatePersonAsync();
        await SetRequiresSupplierAsync(person.CategoryId, true);
        try
        {
            await CheckSupplierAsync(person);
        }
        finally
        {
            await SetRequiresSupplierAsync(person.CategoryId, false); // The other tests share the categories.
        }
    }

    private async Task CheckSupplierAsync(Person person)
    {
        var (id, draft) = await CompleteDraftAsync(person);
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Should().Be(("needed_to_submit", "supplierId"));

        var input = Input(person, draft);
        input["supplierName"] = "  Roadside workshop ";
        draft = await UpdateAsync(person, id, input);
        draft.GetProperty("supplierName").GetString().Should().Be("Roadside workshop");
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Request_BelongsToItsEmployeeOnly()
    {
        var person = await CreatePersonAsync();
        var other = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        var attachment = draft.GetProperty("attachments")[0].GetProperty("id").GetInt64();

        (await other.Client.GetFromJsonAsync<JsonElement>(Url)).GetArrayLength().Should().Be(0);
        foreach (var response in new[]
        {
            await other.Client.GetAsync($"{Url}/{id}"),
            await other.Client.PutAsJsonAsync($"{Url}/{id}", Input(other, draft)),
            await SubmitAsync(other, id, draft),
            await other.Client.PostAsJsonAsync($"{Url}/{id}/delete", new { rowVersion = Version(draft) }),
            await UploadAsync(other.Client, $"{Url}/{id}/attachments?kind=Invoice"),
            await other.Client.PostAsync($"{Url}/{id}/attachments/{attachment}/remove", null),
            await other.Client.GetAsync($"{Url}/{id}/attachments/{attachment}"),
        })
        {
            response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        (await shared.CreateClient().GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var (stranger, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.VehicleView], ScopeType.All, null, SharedApi.LongAgo);
        (await stranger.GetAsync(Url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UserWithoutAnEmployee_CannotMakeARequest()
    {
        var (client, _, _) = await shared.SignInWithUserAsync(
            [PermissionKeys.ExpenseCreate], ScopeType.Own, null, SharedApi.LongAgo);

        (await RefusedAsync(await client.PostAsJsonAsync(Url, new { hasVat = false }))).Code.Should().Be("no_employee");
    }

    [Fact]
    public async Task DeletedDraft_AndRemovedReceipt_AreHiddenButKept()
    {
        var person = await CreatePersonAsync();
        var (id, draft) = await CompleteDraftAsync(person);
        var attachment = draft.GetProperty("attachments")[0].GetProperty("id").GetInt64();
        var removed = await person.Client.PostAsync($"{Url}/{id}/attachments/{attachment}/remove", null);
        draft = await removed.Content.ReadFromJsonAsync<JsonElement>();
        draft.GetProperty("attachments").GetArrayLength().Should().Be(0);

        var response = await person.Client.PostAsJsonAsync($"{Url}/{id}/delete", new { rowVersion = Version(draft) });

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await person.Client.GetAsync($"{Url}/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        await using var db = database.CreateContext();
        (await db.Set<ExpenseRequest>().SingleAsync(r => r.Id == id)).DeletedAt.Should().NotBeNull();
        (await db.Set<ExpenseAttachment>().SingleAsync(a => a.Id == attachment)).RemovedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task OldVersion_DoesNotOverwriteANewerOne()
    {
        var person = await CreatePersonAsync();
        var (id, first) = await CompleteDraftAsync(person);
        var newer = Input(person, first);
        newer["remarks"] = "Changed on another device";
        await UpdateAsync(person, id, newer);

        (await RefusedAsync(await person.Client.PutAsJsonAsync($"{Url}/{id}", Input(person, first)))).Code
            .Should().Be("changed_by_someone_else");
        (await RefusedAsync(await SubmitAsync(person, id, first))).Code.Should().Be("changed_by_someone_else");
    }

    [Fact]
    public async Task Choices_OfferOnlyTheOwnVehicles()
    {
        var person = await CreatePersonAsync();
        await CreatePersonAsync();

        var choices = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/choices");

        choices.GetProperty("vehicles").EnumerateArray().Select(v => v.GetProperty("id").GetInt64())
            .Should().Equal(person.VehicleId);
        choices.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("id").GetInt64())
            .Should().Contain(person.CategoryId);
    }

    [Fact]
    public async Task Advance_IsSentWithoutAnInvoice_OnceAdvancesAreSetUp()
    {
        var person = await CreatePersonAsync();
        var input = AdvanceInput(person);
        var draft = await CreateAsync(person, input);
        var id = draft.GetProperty("id").GetInt64();
        draft.GetProperty("requestType").GetString().Should().Be("Advance");
        draft.GetProperty("hasVat").GetBoolean().Should().BeFalse();
        Amounts(draft).Should().Be((null, null, null));

        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("advance_not_set_up");

        await WithAdvanceRulesAsync("500", "30", async () =>
        {
            var choices = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/choices");
            choices.GetProperty("advancesOpen").GetBoolean().Should().BeTrue();
            choices.GetProperty("advanceMaxAmount").GetDecimal().Should().Be(500);

            var response = await SubmitAsync(person, id, draft);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        });
    }

    [Fact]
    public async Task Advance_NeedsBothSettings_AndStaysWithinTheLimit()
    {
        var person = await CreatePersonAsync();
        var input = AdvanceInput(person);
        input["totalAmount"] = 500.01m;
        var draft = await CreateAsync(person, input);
        var id = draft.GetProperty("id").GetInt64();

        await WithAdvanceRulesAsync("500", null, async () =>
            (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("advance_not_set_up"));
        await WithAdvanceRulesAsync("500", "30", async () =>
        {
            (await RefusedAsync(await SubmitAsync(person, id, draft)))
                .Should().Be(("above_advance_limit", "totalAmount"));

            input["totalAmount"] = 500m;
            input["rowVersion"] = Version(draft);
            draft = await UpdateAsync(person, id, input);
            (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        });
    }

    [Fact]
    public async Task Advance_NeedsAQuotation_WhenTheCategorySaysSo()
    {
        var person = await CreatePersonAsync();
        await SetNeedsQuotationAsync(person.CategoryId, true);
        try
        {
            var draft = await CreateAsync(person, AdvanceInput(person));
            var id = draft.GetProperty("id").GetInt64();
            var choices = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/choices");
            choices.GetProperty("categories").EnumerateArray()
                .Single(c => c.GetProperty("id").GetInt64() == person.CategoryId)
                .GetProperty("advanceNeedsQuotation").GetBoolean().Should().BeTrue();

            await WithAdvanceRulesAsync("500", "30", async () =>
            {
                (await RefusedAsync(await SubmitAsync(person, id, draft)))
                    .Should().Be(("quotation_needed", "quotation"));

                draft = await AttachAsync(person, id, "Support");
                var quotation = draft.GetProperty("attachments")[0].GetProperty("id").GetInt64();
                var removed = await person.Client.PostAsync($"{Url}/{id}/attachments/{quotation}/remove", null);
                draft = await removed.Content.ReadFromJsonAsync<JsonElement>();
                (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("quotation_needed");

                draft = await AttachAsync(person, id, "Support");
                (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
            });

            // The switch is about advances only.
            var (paidId, paid) = await CompleteDraftAsync(person);
            (await SubmitAsync(person, paidId, paid)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
        finally
        {
            await SetNeedsQuotationAsync(person.CategoryId, false); // The other tests share the categories.
        }
    }

    private async Task SetNeedsQuotationAsync(long categoryId, bool value)
    {
        await using var db = database.CreateContext();
        await db.Set<ExpenseCategory>().Where(c => c.Id == categoryId)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.AdvanceNeedsQuotation, value));
    }

    [Fact]
    public async Task Advance_RefusesAPastDayAndAnInvoice_AndKeepsItsType()
    {
        var person = await CreatePersonAsync();
        var input = AdvanceInput(person);
        input["expenseDate"] = Today.AddDays(-1);
        (await RefusedAsync(await person.Client.PostAsJsonAsync(Url, input)))
            .Should().Be(("date_in_past", "expenseDate"));

        input["expenseDate"] = Today;
        var draft = await CreateAsync(person, input);
        var id = draft.GetProperty("id").GetInt64();
        (await RefusedAsync(await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Invoice"))).Code
            .Should().Be("invoice_not_for_advance");
        await AttachAsync(person, id, "Support");

        var other = await person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}");
        var changed = await UpdateAsync(person, id, Input(person, other));
        changed.GetProperty("requestType").GetString().Should().Be("Advance");
    }

    [Fact]
    public async Task Advance_NeedsAVehicleAssignedOnTheExpectedDay()
    {
        var person = await CreatePersonAsync(to: Today.AddDays(2));
        var input = AdvanceInput(person);
        var draft = await CreateAsync(person, input);
        var id = draft.GetProperty("id").GetInt64();

        await WithAdvanceRulesAsync("500", "30", async () =>
            (await RefusedAsync(await SubmitAsync(person, id, draft)))
                .Should().Be(("vehicle_not_authorized", "vehicleId")));
    }

    private static Dictionary<string, object?> AdvanceInput(Person person)
    {
        var input = Input(person);
        input["requestType"] = "Advance";
        input["expenseDate"] = Today.AddDays(5);
        input["totalAmount"] = 400m;
        return input;
    }

    /// <summary>The settings are shared by all tests, so they are cleared again.</summary>
    private async Task WithAdvanceRulesAsync(string? maxAmount, string? days, Func<Task> test)
    {
        await SetSettingAsync(SettingKeys.AdvanceMaxAmount, maxAmount);
        await SetSettingAsync(SettingKeys.AdvanceSettlementDays, days);
        try
        {
            await test();
        }
        finally
        {
            await SetSettingAsync(SettingKeys.AdvanceMaxAmount, null);
            await SetSettingAsync(SettingKeys.AdvanceSettlementDays, null);
        }
    }

    private async Task SetSettingAsync(string key, string? value)
    {
        await using var db = database.CreateContext();
        await db.Set<SystemSetting>().Where(s => s.Key == key)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Value, value));
    }

    private async Task SetRequiresSupplierAsync(long categoryId, bool value)
    {
        await using var db = database.CreateContext();
        await db.Set<ExpenseCategory>().Where(c => c.Id == categoryId)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.RequiresSupplier, value));
    }

    private static Dictionary<string, object?> Input(Person person, JsonElement? saved = null) => new()
    {
        ["vehicleId"] = person.VehicleId, ["categoryId"] = person.CategoryId, ["expenseDate"] = Today,
        ["totalAmount"] = 230.50m, ["hasVat"] = true, ["remarks"] = "Filled up on the way to the site",
        ["rowVersion"] = saved is { } record ? Version(record) : null,
    };

    private static string Version(JsonElement record) => record.GetProperty("rowVersion").GetString()!;

    private static async Task<JsonElement> CreateAsync(Person person, object input)
    {
        var response = await person.Client.PostAsJsonAsync(Url, input);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> UpdateAsync(Person person, long id, object input)
    {
        var response = await person.Client.PutAsJsonAsync($"{Url}/{id}", input);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string url, byte[]? file = null) =>
        client.PostAsync(url,
            new MultipartFormDataContent { { new ByteArrayContent(file ?? Pdf), "file", "receipt.pdf" } });

    private static async Task<JsonElement> AttachAsync(Person person, long id, string kind)
    {
        var response = await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind={kind}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<(long Id, JsonElement Draft)> CompleteDraftAsync(
        Person person, decimal amount = 230.50m)
    {
        var input = Input(person);
        input["totalAmount"] = amount;
        var id = (await CreateAsync(person, input)).GetProperty("id").GetInt64();
        return (id, await AttachAsync(person, id, "Invoice"));
    }

    private static Task<HttpResponseMessage> SubmitAsync(Person person, long id, JsonElement record) =>
        person.Client.PostAsJsonAsync($"{Url}/{id}/submit", new { rowVersion = Version(record) });

    private static async Task<(string Code, string? Field)> RefusedAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("code").GetString()!,
            body.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

    /// <summary>An employee with a sign-in, a department manager who may approve, a vehicle assigned for the given days, and a category.</summary>
    private async Task<Person> CreatePersonAsync(
        DateOnly? from = null, DateOnly? to = null)
    {
        var (client, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.ExpenseCreate, PermissionKeys.ExpenseViewOwn], ScopeType.Own, null, SharedApi.LongAgo);
        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Branch" };
        db.Add(branch);
        await db.SaveChangesAsync();
        var department = new Department { Code = SharedApi.NewCode(), Name = "Department", BranchId = branch.Id };
        db.Add(department);
        await db.SaveChangesAsync();
        var employee = new Employee
        {
            EmployeeNo = SharedApi.NewCode(), Name = "Driver", BranchId = branch.Id, DepartmentId = department.Id,
            JobTitle = "Driver", Mobile = "+966500000000",
        };
        var vehicle = new Vehicle
        {
            Brand = "Toyota", Model = "Hilux", Year = 2024, BranchId = branch.Id, DepartmentId = department.Id,
            VehicleTypeId = await db.Set<VehicleType>().Where(t => t.NameEn == "Car").Select(t => t.Id).SingleAsync(),
        };
        vehicle.SetPlate(SharedApi.NewCode());
        // One of the categories of a new database: adding one would disturb the tests of that list.
        var category = await db.Set<ExpenseCategory>().FirstAsync(c => !c.RequiresSupplier && !c.IsFine
            && c.IsActive && !db.Set<ExpenseCategory>().Any(child => child.ParentId == c.Id));
        db.AddRange(employee, vehicle);
        await db.SaveChangesAsync();
        db.Add(new VehicleAssignment
        {
            VehicleId = vehicle.Id, EmployeeId = employee.Id, IsPrimary = false,
            AssignmentTypeId = await db.Set<VehicleAssignmentType>().Select(t => t.Id).FirstAsync(),
            ValidFrom = from ?? Today.AddDays(-30), ValidTo = to,
        });
        await db.SaveChangesAsync();
        await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmployeeId, employee.Id));

        var manager = new Employee
        {
            EmployeeNo = SharedApi.NewCode(), Name = "Manager", BranchId = branch.Id, DepartmentId = department.Id,
            JobTitle = "Manager", Mobile = "+966500000001",
        };
        db.Add(manager);
        await db.SaveChangesAsync();
        department.ManagerEmployeeId = manager.Id;
        await db.SaveChangesAsync();
        var managerUserId = await UserAsync();
        await db.Users.Where(u => u.Id == managerUserId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmployeeId, manager.Id));
        await shared.AssignAsync(
            managerUserId, [PermissionKeys.ExpenseApprove], ScopeType.Department, department.Id, SharedApi.LongAgo);
        return new Person(
            client, userId, employee.Id, vehicle.Id, category.Id, branch.Id, department.Id, managerUserId);
    }
}
