using System.Globalization;
using System.Security.Cryptography;
using Fems.Application.Common;
using Fems.Application.Files;
using Fems.Application.Settings;
using Fems.Domain.Files;
using Fems.Domain.Settings;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Files;

public sealed class FileStore(FemsDbContext db, IFileStorage storage) : IFileStore
{
    public async Task<StoredFile> AddAsync(
        FileUpload upload, IReadOnlyList<FileType> allowed, CancellationToken cancellationToken)
    {
        if (upload.Size == 0) throw new RuleException(RuleCodes.FileEmpty, "file");
        if (upload.Size > await MaxBytesAsync(cancellationToken)) throw new RuleException(RuleCodes.FileTooLarge, "file");

        using var buffer = new MemoryStream((int)upload.Size);
        await upload.Content.CopyToAsync(buffer, cancellationToken);
        var content = buffer.ToArray();
        var name = FileType.CleanName(upload.Name);
        var type = FileType.Find(name, content, allowed) ?? throw new RuleException(RuleCodes.FileType, "file");

        var file = new StoredFile
        {
            OriginalName = name,
            ContentType = type.ContentType,
            Size = content.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)),
            StoragePath = await storage.SaveAsync(content, type.Extensions[0], cancellationToken),
        };
        db.Add(file);
        await db.SaveOrExplainAsync(cancellationToken);
        return file;
    }

    public async Task<FileDownload> OpenAsync(long fileId, CancellationToken cancellationToken)
    {
        var file = await db.Set<StoredFile>().AsNoTracking().SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken)
            ?? throw new NotFoundException();
        var content = storage.Open(file.StoragePath)
            ?? throw new InvalidOperationException($"Stored file {file.Id} is missing on disk.");
        return new FileDownload(file.OriginalName, file.ContentType, content);
    }

    private async Task<long> MaxBytesAsync(CancellationToken cancellationToken)
    {
        var value = await db.Set<SystemSetting>().Where(s => s.Key == SettingKeys.FilesMaxSizeMb)
            .Select(s => s.Value).SingleAsync(cancellationToken);
        return (long)(decimal.Parse(value!, CultureInfo.InvariantCulture) * 1024 * 1024);
    }
}

public static class FilesExtensions
{
    public static IServiceCollection AddFemsFiles(this IServiceCollection services) => services
        .AddSingleton<IFileStorage, LocalFileStorage>()
        .AddScoped<IFileStore, FileStore>();
}
