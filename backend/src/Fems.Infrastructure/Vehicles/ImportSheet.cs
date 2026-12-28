using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ExcelDataReader;
using ExcelDataReader.Exceptions;
using Fems.Application.Common;
using Fems.Application.Vehicles;

namespace Fems.Infrastructure.Vehicles;

/// <summary>One sheet of the import file: the rows below its headings that have something in them.</summary>
internal sealed record ImportSheet(string Name, IReadOnlyList<ImportRow> Rows)
{
    private const int HeadingsWithin = 5; // The headings are in one of the first rows.
    private const long LargestUnpacked = 60 * 1024 * 1024;

    /// <summary>Reads the sheets with these headings. Refuses a file that is not the template.</summary>
    public static IReadOnlyDictionary<string, ImportSheet> Read(
        MemoryStream content, IReadOnlyDictionary<string, string[]> headings, List<ImportIssue> issues)
    {
        try
        {
            using (var zip = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true))
            {
                // A small file can unpack to one that fills the memory.
                if (zip.Entries.Sum(e => e.Length) > LargestUnpacked) throw new RuleException(RuleCodes.FileTooLarge);
            }

            content.Position = 0;
            using var reader = ExcelReaderFactory.CreateOpenXmlReader(content);
            var sheets = new Dictionary<string, ImportSheet>();
            do
            {
                if (headings.TryGetValue(reader.Name, out var wanted))
                {
                    sheets[reader.Name] = new ImportSheet(reader.Name, ReadRows(reader, wanted, issues));
                }
            }
            while (reader.NextResult());

            return sheets.Count == headings.Count ? sheets : throw new RuleException(RuleCodes.ImportTemplate);
        }
        catch (Exception e) when (e is ExcelReaderException or InvalidDataException or XmlException)
        {
            throw new RuleException(RuleCodes.ImportTemplate);
        }
    }

    private static List<ImportRow> ReadRows(IExcelDataReader reader, string[] wanted, List<ImportIssue> issues)
    {
        Dictionary<string, int>? columns = null;
        var rows = new List<ImportRow>();
        for (var number = 1; reader.Read(); number++)
        {
            if (columns is null)
            {
                columns = FindHeadings(reader, wanted);
                if (columns is null && number == HeadingsWithin) break;
                continue;
            }

            var cells = new Dictionary<string, object>();
            foreach (var (heading, i) in columns)
            {
                if (i >= reader.FieldCount) continue;
                if (reader.GetCellError(i) is not null) cells[heading] = ImportRow.Error;
                else if (reader.GetValue(i) is { } value && value is not string { Length: 0 }) cells[heading] = value;
            }

            var row = new ImportRow(reader.Name, number, cells, issues);
            if (!row.IsEmpty) rows.Add(row);
        }

        return columns is null ? throw new RuleException(RuleCodes.ImportTemplate) : rows;
    }

    private static Dictionary<string, int>? FindHeadings(IExcelDataReader reader, string[] wanted)
    {
        var found = new Dictionary<string, int>();
        for (var i = 0; i < reader.FieldCount; i++)
        {
            // The template marks the headings that must be filled with a star.
            if (reader.GetValue(i) is string text) found.TryAdd(text.TrimEnd('*', ' ').Trim(), i);
        }

        return wanted.All(found.ContainsKey) ? wanted.ToDictionary(h => h, h => found[h]) : null;
    }
}

/// <summary>Reads the cells of one row, and writes down what is wrong with them. Each cell gets one issue at most.</summary>
internal sealed class ImportRow(
    string sheet, int number, IReadOnlyDictionary<string, object> cells, List<ImportIssue> issues)
{
    /// <summary>In place of the value, when the cell shows an error such as #REF!.</summary>
    public static readonly object Error = new();

    private readonly HashSet<string> _refused = [];

    public bool IsEmpty => cells.Keys.All(heading => cells[heading] != Error && Read(heading) is null);

    public bool HasIssues => _refused.Count > 0;

    public void Refuse(string heading, ImportProblem problem)
    {
        if (_refused.Add(heading)) issues.Add(new ImportIssue(sheet, number, heading, problem));
    }

    /// <summary>The text without spaces around it. Null when the cell is empty.</summary>
    public string? Text(string heading)
    {
        if (cells.GetValueOrDefault(heading) == Error)
        {
            Refuse(heading, ImportProblem.ExcelError);
            return null;
        }

        return Read(heading);
    }

    public string? Needed(string heading)
    {
        var text = Text(heading);
        if (text is null) Refuse(heading, ImportProblem.Required); // Does nothing when the cell has an error.
        return text;
    }

    public int? Whole(string heading)
    {
        if (Text(heading) is not { } text) return null;
        if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole)) return whole;
        Refuse(heading, ImportProblem.WrongValue);
        return null;
    }

    /// <summary>A date of Excel, or a text with a Gregorian or Hijri date. The export of Absher writes "-" for none.</summary>
    public DateOnly? Date(string heading)
    {
        if (Text(heading) is not { } text || text == "-") return null;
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

    private string? Read(string heading) => cells.GetValueOrDefault(heading) switch
    {
        null => null,
        string text => string.IsNullOrWhiteSpace(text) ? null : text.Trim(),
        double value => value.ToString("0.###############", CultureInfo.InvariantCulture),
        IFormattable value => value.ToString(null, CultureInfo.InvariantCulture),
        var value => value.ToString(),
    };
}
