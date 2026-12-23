using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Fems.Application.Common;

public sealed class CompanySettings
{
    public const string Section = "Company";

    [Required]
    public required string TimeZone { get; init; }
}

/// <summary>The date where the company is. In Riyadh a new day starts at 21:00 UTC.</summary>
public sealed class CompanyClock(TimeProvider clock, IOptions<CompanySettings> settings)
{
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        clock.GetUtcNow(), settings.Value.TimeZone).DateTime);
}
