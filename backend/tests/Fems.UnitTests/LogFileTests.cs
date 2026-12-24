using Fems.Infrastructure.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fems.UnitTests;

public class LogFileTests
{
    [Fact]
    public async Task Log_WhenAFileIsFull_ContinuesInANewFile()
    {
        var folder = Directory.CreateTempSubdirectory("fems-logs-");
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["LogFiles:Directory"] = folder.FullName,
            ["LogFiles:MaxFileBytes"] = "500",
        }).Build();

        await using (var services = new ServiceCollection()
            .AddFemsLogging(configuration, folder.FullName).BuildServiceProvider())
        {
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Test");
            for (var i = 1; i <= 20; i++) logger.LogInformation("Entry number {Number} of the test", i);
        }

        var files = folder.GetFiles();
        var log = string.Concat(files.Select(f => File.ReadAllText(f.FullName)));
        folder.Delete(recursive: true);
        files.Should().HaveCountGreaterThan(1);
        log.Should().Contain("\"Number\":1,").And.Contain("\"Number\":20,");
    }
}
