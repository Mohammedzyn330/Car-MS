using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Domain.Access;
using Fems.Domain.Users;
using Fems.IntegrationTests.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Fems.IntegrationTests.SharedApi;

namespace Fems.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public sealed class LoginTests(TestDatabase database, SharedApi shared)
    : IAsyncLifetime, IClassFixture<SharedApi>
{
    private const string Password = SharedApi.Password;
    private const string Wrong = SharedApi.WrongPassword;

    private readonly string _email = $"user-{Guid.NewGuid():N}@example.test";

    public async Task InitializeAsync() =>
        (await CreateUserAsync(_email, Password)).Succeeded.Should().BeTrue();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_RightPassword_StartsSecureSession()
    {
        var client = shared.CreateClient();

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
        var api = shared.CreateApi(requestsPerMinute: 10, environment);

        var response = await LoginAsync(shared.CreateClient(api), _email, Password);

        response.Headers.GetValues("Set-Cookie").Should().ContainSingle().Which.Should().StartWith(expectedStart);
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownEmail_GiveTheSameAnswer()
    {
        var wrongPassword = await ReadProblemAsync(await LoginAsync(shared.CreateClient(), _email, Wrong));
        var unknownEmail = await ReadProblemAsync(await LoginAsync(shared.CreateClient(), "nobody@example.test", Wrong));

        wrongPassword.Should().Be((HttpStatusCode.Unauthorized, "invalid_credentials"));
        unknownEmail.Should().Be(wrongPassword);
    }

    [Fact]
    public async Task Login_FiveWrongTries_LocksFor15Minutes()
    {
        var client = shared.CreateClient();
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
        var client = shared.CreateClient();

        var answers = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
            (await ReadProblemAsync(await LoginAsync(client, _email, Wrong))).Code));

        answers.Count(code => code == "invalid_credentials").Should().Be(4);
        answers.Count(code => code == "account_locked").Should().Be(8);
    }

    [Fact]
    public async Task Login_RightPassword_ClearsEarlierWrongTries()
    {
        var client = shared.CreateClient();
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

        (await ReadProblemAsync(await LoginAsync(shared.CreateClient(), _email, Password)))
            .Should().Be((HttpStatusCode.Forbidden, "account_deactivated"));
        (await ReadProblemAsync(await LoginAsync(shared.CreateClient(), _email, Wrong)))
            .Should().Be((HttpStatusCode.Unauthorized, "invalid_credentials"));
    }

    [Fact]
    public async Task Login_TooManyRequests_IsRateLimited()
    {
        var api = shared.CreateApi(requestsPerMinute: 2);
        var client = shared.CreateClient(api);
        await LoginAsync(client, "nobody@example.test", Wrong);
        await LoginAsync(client, "nobody@example.test", Wrong);

        (await ReadProblemAsync(await LoginAsync(client, _email, Password)))
            .Should().Be((HttpStatusCode.TooManyRequests, "too_many_requests"));
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task Login_MissingFields_IsBadRequest() =>
        (await LoginAsync(shared.CreateClient(), "", "")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task Language_IsAskedOnce_AndSavedForTheUser()
    {
        var client = shared.CreateClient();
        (await client.PutAsJsonAsync("/api/auth/language", new { language = "ar" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await SharedApi.LoginAsync(client, _email);
        (await LanguageAsync(client)).Should().BeNull("the user has not chosen yet");
        foreach (var wrong in new[] { null, "", "fr", "AR", "en " })
        {
            (await client.PutAsJsonAsync("/api/auth/language", new { language = wrong }))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        (await client.PutAsJsonAsync("/api/auth/language", new { language = "ar" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await LanguageAsync(client)).Should().Be("ar");

        var otherDevice = shared.CreateClient();
        var login = await SharedApi.LoginAsync(otherDevice, _email);
        (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("language").GetString().Should().Be("ar");
    }

    [Fact]
    public async Task Session_ShowsOnlyTheRolesThatCountToday()
    {
        var (client, roleId, userId) = await shared.SignInWithUserAsync([], ScopeType.Own, null, LongAgo);
        await shared.AssignAsync(userId, [], ScopeType.Own, null, LongAgo, LongAgo.AddDays(1));

        await using var db = database.CreateContext();
        var current = await db.Roles.Where(r => r.Id == roleId).Select(r => r.Name).SingleAsync();
        var session = await client.GetFromJsonAsync<JsonElement>("/api/auth/session");
        session.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).Should().Equal(current);
        session.GetProperty("name").GetString().Should().BeNull("this account is not an employee");
    }

    private static async Task<string?> LanguageAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/auth/session")).GetProperty("language").GetString();

    [Fact]
    public async Task Session_WithoutLogin_Is401() =>
        (await GetSessionAsync(shared.CreateClient())).Should().Be(HttpStatusCode.Unauthorized);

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
    public async Task Password_IsStoredAsSaltedPbkdf2Sha512Hash()
    {
        await using var api = new FemsApiFactory("Production", fastPasswords: false);
        await using var scope = api.Services.CreateAsyncScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var user = new User { Email = _email };
        var hash = Convert.FromBase64String(hasher.HashPassword(user, Password));
        hasher.HashPassword(user, Password).Should().NotBe(Convert.ToBase64String(hash), "every hash has its own salt");

        // Identity format 3: marker, hash function (2 = HMAC-SHA512), rounds, salt length.
        hash[0].Should().Be(1);
        hash[4].Should().Be(2);
        System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(5)).Should().Be(210_000);
        System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(9)).Should().Be(16);
    }

    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = shared.CreateClient();
        (await LoginAsync(client, _email, Password)).StatusCode.Should().Be(HttpStatusCode.OK);
        return client;
    }

    private static async Task<HttpStatusCode> GetSessionAsync(HttpClient client, bool passive = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
        if (passive) request.Headers.Add("X-Fems-Passive", "1");
        return (await client.SendAsync(request)).StatusCode;
    }

    private static async Task<(HttpStatusCode Status, string? Code)> ReadProblemAsync(HttpResponseMessage response) =>
        (response.StatusCode, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

    private Task<IdentityResult> CreateUserAsync(string email, string password) => shared.CreateUserAsync(email, password);

    private async Task EditUserAsync(Action<User> edit)
    {
        await using var db = database.CreateContext();
        edit(await db.Users.SingleAsync(u => u.Email == _email));
        await db.SaveChangesAsync();
    }
}
