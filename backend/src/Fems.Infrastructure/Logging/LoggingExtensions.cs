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

    /// <summary>
    /// Logs to the console and to JSON files in the "LogFiles:Directory" folder: a new file each day and when one is full.
    /// Without the size rule the logger would stop writing for the rest of the day at 1 GB, without a warning.
    /// </summary>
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
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: configuration.GetValue("LogFiles:MaxFileBytes", 100_000_000L),
                retainedFileCountLimit: configuration.GetValue("LogFiles:MaxFiles", 100)),
            preserveStaticLogger: true);
    }
}
