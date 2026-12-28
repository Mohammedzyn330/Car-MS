using System.Globalization;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security;

namespace Fems.IntegrationTests;

/// <summary>A filled-in import template. Has only the parts that the import reads.</summary>
internal sealed class VehicleImportFile
{
    /// <summary>Written as a cell with an Excel error.</summary>
    public const string ExcelError = "#REF!";

    public string[] VehicleHeadings { get; } =
    [
        "Check", "Plate number *", "Company *", "Vehicle type *", "Brand *", "Model *", "Year *", "Color",
        "Chassis number (VIN)", "Sequence number", "Branch *", "Department *", "Who owns it *", "Status *", "Odometer (km)",
        "Odometer date", "Istimara issue date", "Istimara expiry date", "Fahas expiry date", "Insurance company",
        "Insurance policy number", "Insurance expiry date", "Main driver (employee number)", "Driver remarks",
    ];

    private static readonly string[] EmployeeHeadings =
    [
        "Check", "Employee number *", "Name *", "Mobile *", "Email", "Branch *", "Department *", "Job title *", "Status *",
        "Reports to (employee number)",
    ];

    private static readonly string[] ListHeadings =
    [
        "Company", "Branch", "Branch code", "Department", "Department code", "Only for branch (empty = all)", "Vehicle type",
    ];

    public List<Dictionary<string, object?>> Vehicles { get; } = [];

    public List<Dictionary<string, object?>> Employees { get; } = [];

    public List<Dictionary<string, object?>> Lists { get; } = [];

    public MultipartFormDataContent ToContent() => ToContent(ToBytes());

    public static MultipartFormDataContent ToContent(byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", "vehicles.xlsx" } };
    }

    public byte[] ToBytes()
    {
        const string package = "http://schemas.openxmlformats.org/package/2006/", office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write("[Content_Types].xml", $"""<Types xmlns="{package}content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/></Types>""");
            Write("_rels/.rels", $"""<Relationships xmlns="{package}relationships"><Relationship Id="rId1" Type="{office}/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            Write("xl/workbook.xml", $"""<workbook xmlns="{main}" xmlns:r="{office}"><sheets><sheet name="Vehicles" sheetId="1" r:id="rId1"/><sheet name="Employees" sheetId="2" r:id="rId2"/><sheet name="Lists" sheetId="3" r:id="rId3"/></sheets></workbook>""");
            Write("xl/_rels/workbook.xml.rels", $"""<Relationships xmlns="{package}relationships">{string.Concat(Enumerable.Range(1, 3).Select(i => $"""<Relationship Id="rId{i}" Type="{office}/worksheet" Target="worksheets/sheet{i}.xml"/>"""))}</Relationships>""");
            Write("xl/worksheets/sheet1.xml", Sheet(VehicleHeadings, Vehicles, 1));
            Write("xl/worksheets/sheet2.xml", Sheet(EmployeeHeadings, Employees, 1));
            Write("xl/worksheets/sheet3.xml", Sheet(ListHeadings, Lists, 3)); // Below an explanation, as in the template.

            void Write(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(xml);
            }

            string Sheet(string[] headings, List<Dictionary<string, object?>> rows, int first) =>
                $"""<worksheet xmlns="{main}"><sheetData>{Row(first, headings)}{string.Concat(rows.Select((row, i) => Row(first + 1 + i, [.. headings.Select(h => row.GetValueOrDefault(h.TrimEnd('*', ' ')))])))}</sheetData></worksheet>""";
        }

        return stream.ToArray();
    }

    private static string Row(int number, object?[] cells) => $"""<row r="{number}">{string.Concat(cells.Select((value, i) => Cell($"{(char)('A' + i)}{number}", value)))}</row>""";

    private static string Cell(string address, object? value) => value switch
    {
        null => "",
        ExcelError => $"""<c r="{address}" t="e"><v>{ExcelError}</v></c>""",
        string text => $"""<c r="{address}" t="inlineStr"><is><t xml:space="preserve">{SecurityElement.Escape(text)}</t></is></c>""",
        IFormattable number => $"""<c r="{address}"><v>{number.ToString(null, CultureInfo.InvariantCulture)}</v></c>""",
        _ => throw new ArgumentException("Not a cell value", nameof(value)),
    };
}
