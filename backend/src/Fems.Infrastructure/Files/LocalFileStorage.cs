using Fems.Application.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Fems.Infrastructure.Files;

/// <summary>Files on the server's disk, in a folder that the website cannot serve.</summary>
public sealed class LocalFileStorage(IConfiguration configuration, IHostEnvironment environment) : IFileStorage
{
    public async Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString("N");
        var path = $"{id[..2]}/{id}{extension}";
        var full = FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var file = new FileStream(full, FileMode.CreateNew, FileAccess.Write);
        await file.WriteAsync(content, cancellationToken);
        return path;
    }

    public Stream? Open(string path)
    {
        var full = FullPath(path);
        return File.Exists(full) ? new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    private string FullPath(string path)
    {
        var root = Path.GetFullPath(Folder()) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, path));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? full
            : throw new InvalidOperationException("The stored path leaves the file folder.");
    }

    private string Folder()
    {
        var folder = configuration["Files:Directory"];
        if (string.IsNullOrWhiteSpace(folder))
        {
            // On a developer's computer only. A server must say where the files go, and back that folder up.
            folder = environment.IsDevelopment()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fems", "files")
                : throw new InvalidOperationException("The setting 'Files:Directory' is missing. See docs/Dev-Environment.md.");
        }

        var full = Path.GetFullPath(folder, environment.ContentRootPath);
        var program = Path.GetFullPath(environment.ContentRootPath).TrimEnd(Path.DirectorySeparatorChar);
        if ((full + Path.DirectorySeparatorChar).StartsWith(program + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("'Files:Directory' must be outside the folder of the program.");
        }

        return full;
    }
}
