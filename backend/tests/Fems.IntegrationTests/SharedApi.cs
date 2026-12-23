using System.Net.Http.Json;
using Fems.Domain.Users;
using Fems.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.IntegrationTests;

/// <summary>One API for a whole test class, because starting it is slow. Each test makes its own users.</summary>
public sealed class SharedApi(TestDatabase database) : IAsyncLifetime
{
    public const string Password = "Test-only-pass1";
    public const string WrongPassword = "Wrong-pass1";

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

    public sealed class MovableClock : TimeProvider
    {
        private TimeSpan _moved;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _moved;

        public void Move(int minutes) => _moved += TimeSpan.FromMinutes(minutes);
    }
}
