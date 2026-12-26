using Fems.Application.Files;

namespace Fems.UnitTests;

public class FileTypeTests
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 test"u8];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2];
    private static readonly byte[] Program = [0x4D, 0x5A, 0x90, 0x00, 1, 2];

    [Theory]
    [InlineData("invoice.pdf", "pdf", "application/pdf")]
    [InlineData("INVOICE.PDF", "pdf", "application/pdf")]
    [InlineData("photo.jpg", "jpeg", "image/jpeg")]
    [InlineData("photo.jpeg", "jpeg", "image/jpeg")]
    [InlineData("scan.png", "png", "image/png")]
    public void Find_NameAndContentAgree_GivesTheType(string name, string content, string expected) =>
        FileType.Find(name, Bytes(content), FileType.Documents)!.ContentType.Should().Be(expected);

    [Theory]
    [InlineData("virus.pdf", "program")]
    [InlineData("virus.exe", "program")]
    [InlineData("invoice.exe", "pdf")]
    [InlineData("invoice.pdf", "png")]
    [InlineData("photo.png", "jpeg")]
    [InlineData("invoice", "pdf")]
    [InlineData("invoice.pdf.html", "pdf")]
    [InlineData("invoice.pdf", "empty")]
    public void Find_AnythingElse_IsRefused(string name, string content) =>
        FileType.Find(name, Bytes(content), FileType.Documents).Should().BeNull();

    [Fact]
    public void Find_ForAPicture_RefusesAPdf() => FileType.Find("a.pdf", Pdf, FileType.Pictures).Should().BeNull();

    [Theory]
    [InlineData("C:\\Users\\a\\invoice.pdf", "invoice.pdf")]
    [InlineData("../../etc/invoice.pdf", "invoice.pdf")]
    [InlineData("  فاتورة.pdf ", "فاتورة.pdf")]
    [InlineData("in\u202Evoice\r\n.pdf", "invoice.pdf")]
    public void CleanName_KeepsOnlyTheName(string given, string expected) =>
        FileType.CleanName(given).Should().Be(expected);

    [Fact]
    public void CleanName_ShortensAndKeepsTheExtension()
    {
        var name = FileType.CleanName(new string('a', 500) + ".pdf");

        name.Should().HaveLength(200).And.EndWith(".pdf");
    }

    private static byte[] Bytes(string kind) => kind switch
    {
        "pdf" => Pdf, "png" => Png, "jpeg" => Jpeg, "program" => Program, _ => [],
    };
}
