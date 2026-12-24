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
    public DateTime UtcNow => clock.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        clock.GetUtcNow(), settings.Value.TimeZone).DateTime);

    /// <summary>The company's day at this moment (UTC).</summary>
    public DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), settings.Value.TimeZone).DateTime);

    /// <summary>The moment this day begins where the company is, in UTC.</summary>
    public DateTime StartOfDay(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(
        day.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.FindSystemTimeZoneById(settings.Value.TimeZone));
}
