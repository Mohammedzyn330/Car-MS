using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Fems.IntegrationTests;

public class ErrorHandlingTests
{
    [Fact]
    public async Task Health_Always_ReturnsOk()
    {
        var api = new FemsApiFactory("Development");

        var response = await api.CreateClient().GetAsync("/api/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("""{"status":"ok"}""");
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task UnexpectedError_Always_GivesSafeMessageAndDetailedLogWithoutSecrets()
    {
        var api = new FemsApiFactory("Development");

        var response = await api.CreateClient().GetAsync("/api/dev/error");
        var body = await response.Content.ReadAsStringAsync();
        var problem = JsonDocument.Parse(body).RootElement;
        var reference = problem.GetProperty("traceId").GetString();
        var log = await api.StopAndReadLogAsync();

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        problem.GetProperty("code").GetString().Should().Be("unexpected_error");
        reference.Should().NotBeNullOrEmpty();
        body.Should().NotContain("Demo failure").And.NotContain("Password").And.NotContain("   at ");

        log.Should().Contain(reference).And.Contain("Demo failure").And.Contain("InvalidOperationException")
            .And.Contain("   at ").And.Contain("Password=***").And.NotContain("not-a-real-secret");
    }

    [Fact]
    public async Task UnknownAddress_Always_GivesAReferenceInTheSameFormAsTheLog()
    {
        var api = new FemsApiFactory("Development");

        var response = await api.CreateClient().GetAsync("/api/health/unknown");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        problem.GetProperty("traceId").GetString().Should().MatchRegex("^[0-9a-f]{32}$");
        await api.StopAndReadLogAsync();
    }

    [Fact]
    public async Task DemoError_OutsideDevelopment_DoesNotExist()
    {
        var api = new FemsApiFactory("Production");

        var response = await api.CreateClient().GetAsync("/api/dev/error");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        problem.GetProperty("status").GetInt32().Should().Be(404);
        await api.StopAndReadLogAsync();
    }
}
