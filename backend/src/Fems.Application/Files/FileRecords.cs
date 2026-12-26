using Fems.Domain.Common;
using Fems.Domain.Files;

namespace Fems.Application.Files;

/// <summary>Where the file contents are. The database only holds their description.</summary>
public interface IFileStorage
{
    /// <summary>Saves under a new random name and returns it.</summary>
    Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken);

    /// <summary>Null when the file is not there.</summary>
    Stream? Open(string path);
}

public sealed record FileUpload(string Name, long Size, Stream Content);

public sealed record FileDownload(string Name, string ContentType, Stream Content);

/// <summary>Checks and keeps uploaded files. It does not check who may: the owner of the record does that.</summary>
public interface IFileStore
{
    /// <summary>Saves the file and its record. Refuses a file that is too large or of another type.</summary>
    Task<StoredFile> AddAsync(FileUpload upload, IReadOnlyList<FileType> allowed, CancellationToken cancellationToken);

    Task<FileDownload> OpenAsync(long fileId, CancellationToken cancellationToken);

    /// <summary>The same for a receipt or document, and the activity log says who opened it.</summary>
    /// <param name="record">The record the file belongs to.</param>
    /// <param name="recordName">How people call that record. Null when it has no name yet.</param>
    Task<FileDownload> OpenAndLogAsync(
        long fileId, Entity record, string? recordName, CancellationToken cancellationToken);
}
