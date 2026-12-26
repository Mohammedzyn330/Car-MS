using System.Net.Http.Json;
using System.Net;
using Fems.Domain.Access;
using Fems.Domain.Users;
using Fems.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.IntegrationTests;

/// <summary>One API for a whole test class, because starting it is slow. Each test makes its own users.</summary>
public sealed class SharedApi(TestDatabase database) : IAsyncLifetime
{
    public const string Password = "Test-only-pass1";
    public const string WrongPassword = "Wrong-pass1";

    public static readonly DateOnly LongAgo = new(2020, 1, 1);

    /// <summary>A short code no other test uses.</summary>
    public static string NewCode() => Guid.NewGuid().ToString("N")[..12];

    public MovableClock Clock { get; } = new();

    public FemsApiFactory Api => field ??= CreateApi(requestsPerMinute: 1000);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() =>
        (await Api.StopAndReadLogAsync()).Should().NotContain(Password).And.NotContain(WrongPassword);

    public FemsApiFactory CreateApi(int requestsPerMinute, string environment = "Development") => new(
        environment,
        new()
        {
            ["ConnectionStrings:Default"] = database.ConnectionString,
            ["Auth:LoginRequestsPerMinute"] = requestsPerMinute.ToString(),
            ["Files:UploadsPerMinute"] = "1000",
        },
        Clock);

    // The session cookie is only sent over https.
    public HttpClient CreateClient(FemsApiFactory? api = null) => (api ?? Api).CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<IdentityResult> CreateUserAsync(string email, string password = Password)
    {
        await using var scope = Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<User>>()
            .CreateAsync(new User { Email = email }, password);
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    public async Task<(HttpClient Client, long RoleId, long UserId)> SignInWithUserAsync(
        string[] permissions, ScopeType scope, long? placeId, DateOnly from, DateOnly? to = null)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        (await CreateUserAsync(email)).Succeeded.Should().BeTrue();
        await using var db = database.CreateContext();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var roleId = await AssignAsync(userId, permissions, scope, placeId, from, to);

        var client = CreateClient();
        (await LoginAsync(client, email)).StatusCode.Should().Be(HttpStatusCode.OK);
        return (client, roleId, userId);
    }

    public async Task<long> AssignAsync(
        long userId, string[] permissions, ScopeType scope, long? placeId, DateOnly from, DateOnly? to = null)
    {
        await using var db = database.CreateContext();
        var role = new Role
        {
            Name = $"Test {Guid.NewGuid()}",
            Permissions = [.. permissions.Select(key => new RolePermission { PermissionKey = key })],
        };
        db.Add(role);
        await db.SaveChangesAsync();
        db.Add(new UserRoleAssignment
        {
            UserId = userId,
            RoleId = role.Id,
            ScopeType = scope,
            BranchId = scope == ScopeType.Branch ? placeId : null,
            DepartmentId = scope == ScopeType.Department ? placeId : null,
            ValidFrom = from,
            ValidTo = to,
        });
        await db.SaveChangesAsync();
        return role.Id;
    }

    public sealed class MovableClock : TimeProvider
    {
        private TimeSpan _moved;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _moved;

        public void Move(int minutes) => _moved += TimeSpan.FromMinutes(minutes);
    }
}
