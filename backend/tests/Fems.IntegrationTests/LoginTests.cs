using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Domain.Users;
using Fems.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public sealed class LoginTests(TestDatabase database, LoginTests.SharedApi shared)
    : IAsyncLifetime, IClassFixture<LoginTests.SharedApi>
{
    private const string Password = "Test-only-pass1";
    private const string Wrong = "Wrong-pass1";

    private readonly string _email = $"user-{Guid.NewGuid():N}@example.test";

    /// <summary>One API for all login tests, because starting it is slow. Each test makes its own user.</summary>
    public sealed class SharedApi(TestDatabase database) : IAsyncLifetime
    {
        public MovableClock Clock { get; } = new();

        public FemsApiFactory Api => field ??= CreateApi(database, Clock, requestsPerMinute: 1000);

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync() =>
            (await Api.StopAndReadLogAsync()).Should().Contain("is locked").And.NotContain(Password).And.NotContain(Wrong);
    }

    public sealed class MovableClock : TimeProvider
    {
        private TimeSpan _moved;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _moved;

        public void Move(int minutes) => _moved += TimeSpan.FromMinutes(minutes);
    }

    public async Task InitializeAsync() =>
        (await CreateUserAsync(_email, Password)).Succeeded.Should().BeTrue();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_RightPassword_StartsSecureSession()
    {
        var client = CreateClient();

        var response = await LoginAsync(client, $"  {_email.ToUpperInvariant()} ", Password);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        session.GetProperty("email").GetString().Should().Be(_email);
        session.GetProperty("idleMinutes").GetInt32().Should().Be(30);
        response.Headers.GetValues("Set-Cookie").Should().ContainSingle()
            .Which.ToLowerInvariant().Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=strict");
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Development", "fems=")]
    [InlineData("Production", "__Host-fems=")]
    public async Task Login_CookieName_FitsTheEnvironment(string environment, string expectedStart)
    {
        var api = CreateApi(database, shared.Clock, requestsPerMinute: 10, environment);

        var response = await LoginAsync(CreateClient(api), _email, Password);

        response.Headers.GetValues("Set-Cookie").Should().ContainSingle().Which.Should().StartWith(expectedStart);
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownEmail_GiveTheSameAnswer()
    {
        var wrongPassword = await ReadProblemAsync(await LoginAsync(CreateClient(), _email, Wrong));
        var unknownEmail = await ReadProblemAsync(await LoginAsync(CreateClient(), "nobody@example.test", Wrong));

        wrongPassword.Should().Be((HttpStatusCode.Unauthorized, "invalid_credentials"));
        unknownEmail.Should().Be(wrongPassword);
    }

    [Fact]
    public async Task Login_FiveWrongTries_LocksFor15Minutes()
    {
        var client = CreateClient();
        for (var i = 1; i <= 4; i++)
        {
            (await ReadProblemAsync(await LoginAsync(client, _email, Wrong))).Code.Should().Be("invalid_credentials");
        }

        var fifth = await LoginAsync(client, _email, Wrong);
        (await fifth.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("minutes").GetInt32().Should().Be(15);
        (await ReadProblemAsync(await LoginAsync(client, _email, Password)))
            .Should().Be((HttpStatusCode.Forbidden, "account_locked"), "the right password does not open a locked account");

        await EditUserAsync(u => u.LockoutEnd = DateTime.UtcNow.AddSeconds(-1));
        (await LoginAsync(client, _email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_ManyWrongTriesAtOnce_StillLocksAfterFive()
    {
        var client = CreateClient();

        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            (await ReadProblemAsync(await LoginAsync(client, _email, Wrong))).Code));

        answers.Count(code => code == "invalid_credentials").Should().Be(4);
        answers.Count(code => code == "account_locked").Should().Be(8);
    }

    [Fact]
    public async Task Login_RightPassword_ClearsEarlierWrongTries()
    {
        var client = CreateClient();
        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 4; i++) await LoginAsync(client, _email, Wrong);
            (await LoginAsync(client, _email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Login_DeactivatedUser_IsRefusedAndOnlyToldWithTheRightPassword()
    {
        await EditUserAsync(u => u.IsActive = false);

        (await ReadProblemAsync(await LoginAsync(CreateClient(), _email, Password)))
            .Should().Be((HttpStatusCode.Forbidden, "account_deactivated"));
        (await ReadProblemAsync(await LoginAsync(CreateClient(), _email, Wrong)))
            .Should().Be((HttpStatusCode.Unauthorized, "invalid_credentials"));
    }

    [Fact]
    public async Task Login_TooManyRequests_IsRateLimited()
    {
        var api = CreateApi(database, shared.Clock, requestsPerMinute: 2);
        var client = CreateClient(api);
        await LoginAsync(client, "nobody@example.test", Wrong);
        await LoginAsync(client, "nobody@example.test", Wrong);

        (await ReadProblemAsync(await LoginAsync(client, _email, Password)))
            .Should().Be((HttpStatusCode.TooManyRequests, "too_many_requests"));
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task Login_MissingFields_IsBadRequest() =>
        (await LoginAsync(CreateClient(), "", "")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Session_WithoutLogin_Is401() =>
        (await GetSessionAsync(CreateClient())).Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Session_EndsAfter30MinutesWithoutActivity()
    {
        var client = await SignedInClientAsync();

        shared.Clock.Move(minutes: 10);
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.OK, "this is activity");
        shared.Clock.Move(minutes: 29);
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.OK, "only 29 minutes since the last activity");
        shared.Clock.Move(minutes: 31);
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Session_PassiveCheck_DoesNotCountAsActivity()
    {
        var client = await SignedInClientAsync();

        shared.Clock.Move(minutes: 20);
        (await GetSessionAsync(client, passive: true)).Should().Be(HttpStatusCode.OK);
        shared.Clock.Move(minutes: 11);
        (await GetSessionAsync(client, passive: true)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Session_UserDeactivatedOrPasswordChanged_EndsAtOnce()
    {
        var client = await SignedInClientAsync();
        await EditUserAsync(u => u.SecurityStamp = "changed");
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.Unauthorized);

        client = await SignedInClientAsync();
        await EditUserAsync(u => u.IsActive = false);
        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_EndsTheSession()
    {
        var client = await SignedInClientAsync();

        (await client.PostAsync("/api/auth/logout", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await GetSessionAsync(client)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("short1", "PasswordTooShort")]
    [InlineData("onlyletters", "PasswordNeedsLettersAndNumbers")]
    [InlineData("1234567890", "PasswordNeedsLettersAndNumbers")]
    public async Task CreateUser_WeakPassword_IsRefused(string password, string expectedError) =>
        (await CreateUserAsync($"{Guid.NewGuid():N}@example.test", password)).Errors
            .Should().ContainSingle().Which.Code.Should().Be(expectedError);

    [Fact]
    public async Task CreateUser_EmailThatIsNotAnEmail_IsRefused() =>
        (await CreateUserAsync("not-an-email", Password)).Errors.Should().ContainSingle(e => e.Code == "InvalidEmail");

    [Fact]
    public async Task CreateUser_SameEmailInCapitals_IsRefused() =>
        (await CreateUserAsync(_email.ToUpperInvariant(), Password)).Errors.Should().Contain(e => e.Code == "DuplicateEmail");

    [Fact]
    public async Task CreateUser_SameEmailAtTheSameMoment_CreatesOne()
    {
        var email = $"{Guid.NewGuid():N}@example.test";

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreateUserAsync(email, Password)));

        results.Count(r => r.Succeeded).Should().Be(1);
        results.Where(r => !r.Succeeded).Should().OnlyContain(r => r.Errors.Any(e => e.Code == "DuplicateEmail"));
    }

    [Fact]
    public async Task CreateUser_Password_IsStoredAsSaltedPbkdf2Sha512Hash()
    {
        await using var db = database.CreateContext();
        var hash = Convert.FromBase64String((await db.Users.SingleAsync(u => u.Email == _email)).PasswordHash);

        // Identity format 3: marker, hash function (2 = HMAC-SHA512), rounds, salt length.
        hash[0].Should().Be(1);
        hash[4].Should().Be(2);
        System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(5)).Should().Be(210_000);
        System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(9)).Should().Be(16);
    }

    private static FemsApiFactory CreateApi(
        TestDatabase database, TimeProvider clock, int requestsPerMinute, string environment = "Development") => new(
        environment,
        new()
        {
            ["ConnectionStrings:Default"] = database.ConnectionString,
            ["Auth:LoginRequestsPerMinute"] = requestsPerMinute.ToString(),
        },
        clock);

    // The session cookie is only sent over https.
    private HttpClient CreateClient(FemsApiFactory? api = null) => (api ?? shared.Api).CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = CreateClient();
        (await LoginAsync(client, _email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<HttpStatusCode> GetSessionAsync(HttpClient client, bool passive = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        if (passive) request.Headers.Add("X-Fems-Passive", "1");
        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task<(HttpStatusCode Status, string? Code)> ReadProblemAsync(HttpResponseMessage response) =>
        (response.StatusCode, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

    private async Task<IdentityResult> CreateUserAsync(string email, string password)
    {
        await using var scope = shared.Api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<User>>()
            .CreateAsync(new User { Email = email }, password);
    }

    private async Task EditUserAsync(Action<User> edit)
    {
        await using var db = database.CreateContext();
        edit(await db.Users.SingleAsync(u => u.Email == _email));
        await db.SaveChangesAsync();
    }
}
