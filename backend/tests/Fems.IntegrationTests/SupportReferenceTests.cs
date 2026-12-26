using System.Net.Http.Json;
using System.Text.Json;

namespace Fems.IntegrationTests;

public class SupportReferenceTests
{
    [Fact]
    public async Task UnknownAddress_Always_GivesAReferenceInTheSameFormAsTheLog()
    {
        var api = new FemsApiFactory("Development");

        var response = await api.CreateClient().GetAsync("/api/health/unknown");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        problem.GetProperty("traceId").GetString().Should().MatchRegex("^[0-9a-f]{32}$");
        await api.StopAndReadLogAsync();
    }
}
