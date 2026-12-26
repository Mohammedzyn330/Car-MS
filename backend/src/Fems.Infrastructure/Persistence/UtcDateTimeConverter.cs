using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Fems.Infrastructure.Persistence;

/// <summary>Only UTC goes into the database, and values read back are marked as UTC.</summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => RequireUtc(value),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
{
    private static DateTime RequireUtc(DateTime value) => value.Kind == DateTimeKind.Utc
        ? value
        : throw new InvalidOperationException($"Expected a UTC time but got {value.Kind}.");
}
