using Fems.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests.Database;

[Collection(DatabaseCollection.Name)]
public class SavingTests(TestDatabase database)
{
    private static readonly DateTimeOffset Created = new(2026, 1, 10, 9, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Changed = Created.AddDays(1);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task Add_NewRow_RecordsWhoAndWhenInUtc()
    {
        var id = await AddSettingAsync();

        var saved = await ReadAsync(id);

        saved.CreatedAt.Should().Be(Created.UtcDateTime);
        saved.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        saved.CreatedBy.Should().Be(7);
        saved.UpdatedAt.Should().BeNull();
        saved.UpdatedBy.Should().BeNull();
        saved.RowVersion.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Update_ExistingRow_RecordsTheChangeAndKeepsTheCreator()
    {
        var id = await AddSettingAsync();

        await using (var db = database.CreateContext(userId: 8, new FixedClock(Changed)))
        {
            var setting = await db.SystemSettings.SingleAsync(s => s.Id == id);
            setting.Value = "new";
            db.Update(setting); // Marks every column as changed, including the creator.
            await db.SaveChangesAsync();
        }

        var saved = await ReadAsync(id);
        saved.Value.Should().Be("new");
        saved.CreatedAt.Should().Be(Created.UtcDateTime);
        saved.CreatedBy.Should().Be(7);
        saved.UpdatedAt.Should().Be(Changed.UtcDateTime);
        saved.UpdatedBy.Should().Be(8);
    }

    [Fact]
    public async Task Update_RowChangedBySomeoneElse_IsRefused()
    {
        var id = await AddSettingAsync();
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstCopy = await first.SystemSettings.SingleAsync(s => s.Id == id);
        var secondCopy = await second.SystemSettings.SingleAsync(s => s.Id == id);

        firstCopy.Value = "first";
        await first.SaveChangesAsync();
        secondCopy.Value = "second";
        var save = () => second.SaveChangesAsync();

        await save.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await ReadAsync(id)).Value.Should().Be("first");
    }

    [Fact]
    public async Task Add_DuplicateSettingKey_IsRefused()
    {
        var key = (await ReadAsync(await AddSettingAsync())).Key;
        await using var db = database.CreateContext();
        db.Add(new SystemSetting { Key = key, ValueType = SettingValueType.Text });

        var save = () => db.SaveChangesAsync();

        await save.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Save_ArabicText_IsKept()
    {
        var id = await AddSettingAsync("شركة الأسطول");

        (await ReadAsync(id)).Value.Should().Be("شركة الأسطول");
    }

    private async Task<long> AddSettingAsync(string? value = null)
    {
        await using var db = database.CreateContext(userId: 7, new FixedClock(Created));
        var setting = new SystemSetting
        {
            Key = $"Test.{Guid.NewGuid()}", Value = value, ValueType = SettingValueType.Text,
        };
        db.Add(setting);
        await db.SaveChangesAsync();
        return setting.Id;
    }

    private async Task<SystemSetting> ReadAsync(long id)
    {
        await using var db = database.CreateContext();
        return await db.SystemSettings.SingleAsync(s => s.Id == id);
    }
}
