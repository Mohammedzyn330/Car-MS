using Fems.Domain.Common;

namespace Fems.Domain.Files;

public enum FileScanStatus
{
    /// <summary>No virus scanner is connected yet.</summary>
    NotScanned,
}

/// <summary>A file a user uploaded. The record is kept when another file takes its place.</summary>
public sealed class StoredFile : Entity
{
    /// <summary>What the user called the file. Only shown, never used as a path.</summary>
    public required string OriginalName { get; init; }

    /// <summary>Found from the content, not from what the browser said.</summary>
    public required string ContentType { get; init; }

    public required long Size { get; init; }

    /// <summary>For the duplicate-invoice check (task 2.6).</summary>
    public required string Sha256 { get; init; }

    /// <summary>Where the storage keeps it. A random name.</summary>
    public required string StoragePath { get; init; }

    public FileScanStatus ScanStatus { get; init; }
}
