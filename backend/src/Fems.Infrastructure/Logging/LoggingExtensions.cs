using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Formatting.Compact;
using Serilog.Formatting.Display;

namespace Fems.Infrastructure.Logging;

public static class LoggingExtensions
{
    private const string ConsoleTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}";

    /// <summary>Logs to the console and to one JSON file per day in the "LogFiles:Directory" folder.</summary>
    public static IServiceCollection AddFemsLogging(
        this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        var directory = Path.Combine(contentRoot, configuration["LogFiles:Directory"] ?? "logs");

        return services.AddSerilog(logger => logger
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(new RedactingFormatter(
                new MessageTemplateTextFormatter(ConsoleTemplate, CultureInfo.InvariantCulture)))
            .WriteTo.File(
                new RedactingFormatter(new CompactJsonFormatter()),
                Path.Combine(directory, "fems-.log"),
                rollingInterval: RollingInterval.Day),
            preserveStaticLogger: true);
    }
}
