using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.IntegrationTests;

/// <summary>Runs the real API in memory and writes its log to a temporary folder.</summary>
public sealed class FemsApiFactory(
    string environment, Dictionary<string, string>? settings = null, TimeProvider? clock = null,
    bool fastPasswords = true) : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo _logs = Directory.CreateTempSubdirectory("fems-logs-");

    /// <summary>Where this API keeps uploaded files.</summary>
    public DirectoryInfo Files { get; } = Directory.CreateTempSubdirectory("fems-files-");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment).UseSetting("LogFiles:Directory", _logs.FullName)
            .UseSetting("Files:Directory", Files.FullName);
        foreach (var (key, value) in settings ?? []) builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            if (clock is not null) services.AddSingleton(clock);
            // Hashing is slow on purpose. The tests sign in hundreds of times, so they use fewer rounds.
            if (fastPasswords) services.PostConfigure<PasswordHasherOptions>(options => options.IterationCount = 1000);
            services.AddControllers().AddApplicationPart(typeof(FemsApiFactory).Assembly); // ScopeTestController
        });
    }

    /// <summary>Stops the API so the log is complete, then reads and deletes it.</summary>
    public async Task<string> StopAndReadLogAsync()
    {
        await DisposeAsync();
        var log = "";
        foreach (var file in _logs.GetFiles()) log += await ReadWhenClosedAsync(file.FullName);
        _logs.Delete(recursive: true);
        Files.Delete(recursive: true);
        return log;
    }

    // Program.cs shuts down on its own thread, so the log can stay open briefly after DisposeAsync returns.
    // Opening with FileShare.None succeeds only once the logger has written everything and closed the file.
    private static async Task<string> ReadWhenClosedAsync(string path)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            try
            {
                using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None));
                return await reader.ReadToEndAsync();
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(50);
            }
        }
    }
}
