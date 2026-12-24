using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests.Database;

/// <summary>Checks the real tables, so a later migration that breaks the table rules fails here.</summary>
[Collection(DatabaseCollection.Name)]
public class SchemaTests(TestDatabase database)
{
    private sealed record Column(string TableName, string ColumnName, string DataType, string IsNullable);

    [Fact]
    public async Task Migrations_FromEmpty_MatchTheCode()
    {
        await using var db = database.CreateContext();

        (await db.Database.GetAppliedMigrationsAsync()).Should().NotBeEmpty();
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        db.Database.HasPendingModelChanges().Should().BeFalse("every model change needs a migration");
    }

    [Fact]
    public async Task EveryTable_HasIdAuditColumnsAndRowVersion()
    {
        string[] required =
        [
            "Id bigint NO", "CreatedAt datetime2 NO", "CreatedBy bigint YES",
            "UpdatedAt datetime2 YES", "UpdatedBy bigint YES", "RowVersion timestamp NO",
        ];

        var tables = (await ReadColumnsAsync())
            .Where(c => c.TableName != "AuditLogs") // Never changes, so it has no "updated" columns.
            .GroupBy(c => c.TableName).ToList();

        tables.Should().NotBeEmpty();
        foreach (var table in tables)
        {
            table.Select(c => $"{c.ColumnName} {c.DataType} {c.IsNullable}")
                .Should().Contain(required, "table {0} must follow the design", table.Key);
        }
    }

    [Fact]
    public async Task NoColumn_UsesAnInexactNumberOrOldDateType()
    {
        string[] forbidden = ["float", "real", "money", "smallmoney", "datetime", "smalldatetime"];

        (await ReadColumnsAsync()).Where(c => forbidden.Contains(c.DataType)).Should().BeEmpty();
    }

    [Fact]
    public async Task EveryTextColumn_ComparesTextTheSameWayOnEveryServer()
    {
        await using var db = database.CreateContext();

        var others = await db.Database.SqlQuery<string>($"""
            SELECT TABLE_NAME + '.' + COLUMN_NAME + ' ' + COLLATION_NAME AS Value
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME <> '__EFMigrationsHistory' AND COLLATION_NAME <> 'Latin1_General_100_CI_AS'
            """).ToListAsync();

        others.Should().BeEmpty("codes and emails that differ only in capital letters are duplicates");
    }

    private async Task<List<Column>> ReadColumnsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Database.SqlQuery<Column>($"""
            SELECT TABLE_NAME AS TableName, COLUMN_NAME AS ColumnName, DATA_TYPE AS DataType, IS_NULLABLE AS IsNullable
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_NAME <> '__EFMigrationsHistory'
            """).ToListAsync();
    }
}
