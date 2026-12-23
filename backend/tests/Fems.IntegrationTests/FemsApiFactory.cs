using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Fems.IntegrationTests;

/// <summary>Runs the real API in memory and writes its log to a temporary folder.</summary>
public sealed class FemsApiFactory(string environment) : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _logs = Directory.CreateTempSubdirectory("fems-logs-");

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder
        .UseEnvironment(environment)
        .UseSetting("LogFiles:Directory", _logs.FullName);

    /// <summary>Stops the API so the log is complete, then reads and deletes it.</summary>
    public async Task<string> StopAndReadLogAsync()
    {
        await DisposeAsync();
        var log = string.Concat(_logs.GetFiles().Select(f => File.ReadAllText(f.FullName)));
        _logs.Delete(recursive: true);
        return log;
    }
}
