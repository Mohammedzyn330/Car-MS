using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Imports;

namespace Fems.Infrastructure.Imports;

/// <summary>The sheet of an import file that has the headings, with the rows below them that have something in them.</summary>
/// <param name="Above">The texts above the headings.</param>
internal sealed record ImportSheet(IReadOnlyList<string> Above, IReadOnlyList<ImportRow> Rows)
{
    private const int HeadingsWithin = 20; // Tamm writes them in row 12.
    private const long LargestUnpacked = 60 * 1024 * 1024;

    /// <summary>Refuses a file without a sheet that has all the needed headings, and one without rows.</summary>
    /// <param name="optional">Headings that the file may leave out.</param>
    public static async Task<ImportSheet> ReadAsync(
        Stream content, string[] needed, string[] optional, List<ImportIssue> issues, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream(); // The stream of an upload fails in its own way on a file that is no Excel file.
        await content.CopyToAsync(copy, cancellationToken);
        copy.Position = 0;
        try
        {
            using (var zip = new ZipArchive(copy, ZipArchiveMode.Read, leaveOpen: true))
            {
                // A small file can unpack to one that fills the memory.
                if (zip.Entries.Sum(e => e.Length) > LargestUnpacked) throw new RuleException(RuleCodes.FileTooLarge);
            }

            copy.Position = 0;
            using var reader = ExcelReaderFactory.CreateOpenXmlReader(copy);
            do
            {
                if (ReadSheet(reader, needed, optional, issues) is not { } sheet) continue;
                return sheet.Rows.Count > 0 ? sheet : throw new RuleException(RuleCodes.ImportEmpty);
            }
            while (reader.NextResult());

            throw new RuleException(RuleCodes.ImportHeadings);
        }
        catch (Exception e) when (e is ExcelReaderException or InvalidDataException or XmlException)
        {
            throw new RuleException(RuleCodes.ImportHeadings);
        }
    }

    private static ImportSheet? ReadSheet(IExcelDataReader reader, string[] needed, string[] optional, List<ImportIssue> issues)
    {
        Dictionary<string, int>? columns = null;
        var (above, rows) = (new List<string>(), new List<ImportRow>());
        for (var number = 1; reader.Read(); number++)
        {
            if (columns is null)
            {
                columns = FindHeadings(reader, needed, optional);
                if (columns is not null) continue;
                if (number == HeadingsWithin) return null;
                above.AddRange(Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue).OfType<string>());
                continue;
            }

            var cells = new Dictionary<string, object>();
            foreach (var (heading, i) in columns)
            {
                if (i >= reader.FieldCount) continue;
                if (reader.GetCellError(i) is not null) cells[heading] = ImportRow.Error;
                else if (reader.GetValue(i) is { } value && value is not string { Length: 0 }) cells[heading] = value;
            }

            var row = new ImportRow(number, cells, issues);
            if (!row.IsEmpty) rows.Add(row);
        }

        return columns is null ? null : new ImportSheet(above, rows);
    }

    private static Dictionary<string, int>? FindHeadings(IExcelDataReader reader, string[] needed, string[] optional)
    {
        var found = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (reader.GetValue(i) is string text) found.TryAdd(text.Trim(), i);
        }

        return needed.All(found.ContainsKey)
            ? needed.Concat(optional.Where(found.ContainsKey)).ToDictionary(h => h, h => found[h])
            : null;
    }
}

/// <summary>Reads the cells of one row, and writes down what is wrong with them. Each cell gets one issue at most.</summary>
internal sealed class ImportRow(int number, IReadOnlyDictionary<string, object> cells, List<ImportIssue> issues)
{
    /// <summary>In place of the value, when the cell shows an error such as #REF!.</summary>
    public static readonly object Error = new();

    private readonly HashSet<string> _refused = [];

    public bool IsEmpty => cells.Keys.All(heading => cells[heading] != Error && Read(heading) is null);

    public void Refuse(string heading, ImportProblem problem)
    {
        if (_refused.Add(heading)) issues.Add(new ImportIssue(number, heading, problem));
    }

    /// <summary>The text without spaces around it. Null when the cell is empty or has "-", which Tamm writes for none.</summary>
    public string? Text(string heading)
    {
        if (cells.GetValueOrDefault(heading) != Error) return Read(heading);
        Refuse(heading, ImportProblem.ExcelError);
        return null;
    }

    public string? Needed(string heading)
    {
        var text = Text(heading);
        if (text is null) Refuse(heading, ImportProblem.Required); // Does nothing when the cell has an error.
        return text;
    }

    public int? Whole(string heading)
    {
        if (Needed(heading) is not { } text) return null;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var whole)) return whole;
        Refuse(heading, ImportProblem.WrongValue);
        return null;
    }

    /// <summary>A date of Excel, or a text with a Gregorian or Hijri date.</summary>
    public DateOnly? Date(string heading)
    {
        if (Text(heading) is not { } text) return null;
        var date = cells[heading] switch
        {
            DateTime moment => DateOnly.FromDateTime(moment),
            double days and >= 25569 and <= 73050 => DateOnly.FromDateTime(DateTime.FromOADate(days)), // 1970 to 2100
            string => HijriDate.Parse(text),
            _ => null,
        };
        if (date is null) Refuse(heading, ImportProblem.WrongDate);
        return date;
    }

    /// <summary>Two rows may not have the same value.</summary>
    public void CheckOnce(string heading, string? key, HashSet<string> inFile)
    {
        if (key is not null && !inFile.Add(key)) Refuse(heading, ImportProblem.TwiceInFile);
    }

    /// <summary>The same rules as for the form: the ones written on the input record.</summary>
    /// <param name="headings">The heading in the file for each field.</param>
    public void Check<T>(T input, IReadOnlyDictionary<string, string> headings)
    {
        foreach (var parameter in typeof(T).GetConstructors().Single(c => c.IsPublic).GetParameters())
        {
            if (!headings.TryGetValue(parameter.Name!, out var heading)) continue;
            var value = typeof(T).GetProperty(parameter.Name!)!.GetValue(input);
            var rules = parameter.GetCustomAttributes(typeof(ValidationAttribute), inherit: true).Cast<ValidationAttribute>();
            if (rules.Any(rule => !rule.IsValid(value))) Refuse(heading, ImportProblem.WrongValue);
        }
    }

    private string? Read(string heading) => cells.GetValueOrDefault(heading) switch
    {
        null => null,
        string text => string.IsNullOrWhiteSpace(text) || text.Trim() == "-" ? null : text.Trim(),
        double value => value.ToString("0.###############", CultureInfo.InvariantCulture),
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        var value => value.ToString(),
    };
}

/// <summary>Saves the rows of a file in one transaction, or none of them.</summary>
internal static class ImportSaving
{
    /// <summary>A row was refused while saving, after the check found nothing.</summary>
    private sealed class RowRefusedException : Exception;

    /// <returns>False when a row was refused. The row then has an issue.</returns>
    public static async Task<bool> SaveAllAsync(
        this Persistence.FemsDbContext db, Func<Task> save, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await save();
        }
        catch (RowRefusedException)
        {
            return false; // Without the commit nothing is saved.
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>Someone else may have changed something since the check. The refusal then names the row.</summary>
    public static async Task SaveRowAsync(this Persistence.FemsDbContext db, ImportRow row, string heading, Func<Task> save)
    {
        try
        {
            await save();
        }
        catch (RuleException)
        {
            row.Refuse(heading, ImportProblem.Refused);
            throw new RowRefusedException();
        }

        db.ChangeTracker.Clear(); // Otherwise every row makes the next one slower.
    }
}

internal static class ImportAccess
{
    /// <summary>A file can touch any branch, so a role for one branch is not enough.</summary>
    public static async Task EnsureEverythingAsync(
        this IAccessService access, string[] permissions, CancellationToken cancellationToken)
    {
        foreach (var permission in permissions)
        {
            var scope = await access.FindScopeAsync([permission], cancellationToken);
            if (scope is not { All: true }) throw new AccessDeniedException();
        }
    }
}
