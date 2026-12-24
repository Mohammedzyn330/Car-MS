using Fems.Application.Common;
using Fems.Infrastructure.Audit;
using Fems.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Fems.IntegrationTests.Database;

/// <summary>A real SQL Server database, rebuilt from the migrations once per test run.</summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public string ConnectionString { get; } = ReadConnectionString();

    public FemsDbContext CreateContext(long? userId = null, TimeProvider? clock = null) => new(
        (DbContextOptions<FemsDbContext>)new DbContextOptionsBuilder<FemsDbContext>()
            .UseFemsSqlServer(ConnectionString)
            .AddInterceptors(
                new AuditColumnsInterceptor(new TestUser(userId), clock ?? TimeProvider.System),
                new AuditLogInterceptor(new TestUser(userId), clock ?? TimeProvider.System))
            .Options);

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string ReadConnectionString()
    {
        var connectionString = new ConfigurationBuilder()
            .AddUserSecrets<Program>()
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString("Test") ?? throw new InvalidOperationException(
                "The connection string 'Test' is missing. See docs/Dev-Environment.md §3.");

        // The tests delete this database, so never accept another one by mistake.
        var name = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        return name == "Fems_Test"
            ? connectionString
            : throw new InvalidOperationException($"Tests only run on the database Fems_Test, not '{name}'.");
    }

    private sealed record TestUser(long? UserId) : ICurrentUser
    {
        public string? IpAddress => null;

        public string? CorrelationId => null;
    }
}

/// <summary>Test classes in this collection share the database and run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabase>
{
    public const string Name = "Database";
}
