namespace Fems.Application.Files;

/// <summary>The only kinds of file the system takes (BRD 15: check type, size and content).</summary>
public sealed class FileType
{
    public static readonly FileType Pdf = new("application/pdf", [".pdf"], "%PDF-"u8.ToArray());
    public static readonly FileType Jpeg = new("image/jpeg", [".jpg", ".jpeg"], [0xFF, 0xD8, 0xFF]);
    public static readonly FileType Png = new("image/png", [".png"], [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

    public static readonly IReadOnlyList<FileType> Documents = [Pdf, Jpeg, Png];
    public static readonly IReadOnlyList<FileType> Pictures = [Jpeg, Png];

    private readonly byte[] _start;

    private FileType(string contentType, string[] extensions, byte[] start)
    {
        ContentType = contentType;
        Extensions = extensions;
        _start = start;
    }

    public string ContentType { get; }

    public IReadOnlyList<string> Extensions { get; }

    /// <summary>
    /// The type of the content, when the name says the same. So a program that was renamed to "invoice.pdf" is refused.
    /// </summary>
    public static FileType? Find(string name, ReadOnlySpan<byte> content, IReadOnlyList<FileType> allowed)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        foreach (var type in allowed)
        {
            if (type.Extensions.Contains(extension) && content.StartsWith(type._start)) return type;
        }

        return null;
    }

    /// <summary>The name without folders or hidden characters, short enough for the database.</summary>
    public static string CleanName(string name)
    {
        var last = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        var clean = new string([.. last.Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format)]).Trim();
        if (clean.Length <= 200) return clean;

        var extension = Path.GetExtension(clean);
        return extension.Length < 10 ? clean[..(200 - extension.Length)] + extension : clean[..200];
    }
}
