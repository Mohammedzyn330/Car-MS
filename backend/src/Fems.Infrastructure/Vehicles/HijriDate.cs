using System.Globalization;
using System.Text.RegularExpressions;

namespace Fems.Infrastructure.Vehicles;

/// <summary>Dates as people write them in the import file: Gregorian, or Hijri as on Saudi documents.</summary>
public static partial class HijriDate
{
    private const int FirstGregorianYear = 1700;

    private static readonly UmAlQuraCalendar Hijri = new();

    /// <summary>Reads year-month-day. A year before 1700 is Hijri (Umm al-Qura). Null when there is no such day.</summary>
    public static DateOnly? Parse(string text)
    {
        var match = YearMonthDay().Match(text.Trim());
        if (!match.Success) return null;

        var (year, month, day) = (Number(1), Number(2), Number(3));
        if (month is < 1 or > 12 || day < 1) return null;
        if (year >= FirstGregorianYear)
        {
            return day <= DateTime.DaysInMonth(year, month) ? new DateOnly(year, month, day) : null;
        }

        if (year is < 1318 or > 1499 || day > Hijri.GetDaysInMonth(year, month)) return null;
        return DateOnly.FromDateTime(Hijri.ToDateTime(year, month, day, 0, 0, 0, 0));

        int Number(int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^([0-9]{4})[-/]([0-9]{2})[-/]([0-9]{2})$")]
    private static partial Regex YearMonthDay();
}
