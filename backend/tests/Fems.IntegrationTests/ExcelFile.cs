using System.Globalization;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security;

namespace Fems.IntegrationTests;

/// <summary>An Excel file with one sheet. Has only the parts that an import reads.</summary>
internal static class ExcelFile
{
    /// <summary>Written as a cell with an Excel error.</summary>
    public const string Error = "#REF!";

    /// <param name="headingsRow">The row number of the headings.</param>
    /// <param name="above">Texts in column B, from row 1.</param>
    public static MultipartFormDataContent Create(
        string[] headings, IEnumerable<Dictionary<string, object?>> rows, int headingsRow = 1, params string[] above)
    {
        const string package = "http://schemas.openxmlformats.org/package/2006/", office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write("[Content_Types].xml", $"""<Types xmlns="{package}content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/></Types>""");
            Write("_rels/.rels", $"""<Relationships xmlns="{package}relationships"><Relationship Id="rId1" Type="{office}/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Write("xl/workbook.xml", $"""<workbook xmlns="{main}" xmlns:r="{office}"><sheets><sheet name="Any name" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            Write("xl/_rels/workbook.xml.rels", $"""<Relationships xmlns="{package}relationships"><Relationship Id="rId1" Type="{office}/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");
            var top = string.Concat(above.Select((text, i) => Row(i + 1, [null, text])));
            var body = string.Concat(rows.Select((row, i) => Row(headingsRow + 1 + i, [.. headings.Select(h => row.GetValueOrDefault(h))])));
            Write("xl/worksheets/sheet1.xml", $"""<worksheet xmlns="{main}"><sheetData>{top}{Row(headingsRow, headings)}{body}</sheetData></worksheet>""");

            void Write(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(xml);
            }
        }

        return ToContent(stream.ToArray());
    }

    public static MultipartFormDataContent ToContent(byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", "list.xlsx" } };
    }

    private static string Row(int number, object?[] cells) =>
        $"""<row r="{number}">{string.Concat(cells.Select((value, i) => Cell($"{(char)('A' + i)}{number}", value)))}</row>""";

    private static string Cell(string address, object? value) => value switch
    {
        null => "",
        Error => $"""<c r="{address}" t="e"><v>{Error}</v></c>""",
        string text => $"""<c r="{address}" t="inlineStr"><is><t xml:space="preserve">{SecurityElement.Escape(text)}</t></is></c>""",
        IFormattable number => $"""<c r="{address}"><v>{number.ToString(null, CultureInfo.InvariantCulture)}</v></c>""",
        _ => throw new ArgumentException("Not a cell value", nameof(value)),
    };
}
