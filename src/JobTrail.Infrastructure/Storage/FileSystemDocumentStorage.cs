using System.Security.Cryptography;
using JobTrail.Application.Documents;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Storage;

/// <summary>The documents folder on disk. Every path is checked to stay inside it.</summary>
internal sealed class FileSystemDocumentStorage : IDocumentStorage
{
    private const int MaxNameAttempts = 1000;

    public FileSystemDocumentStorage(IOptions<DocumentsOptions> options, DataDirectory data, IHostEnvironment environment)
    {
        var configured = options.Value.RootPath;
        Root = string.IsNullOrWhiteSpace(configured)
            ? data.Combine("documents")
            : Path.GetFullPath(configured, environment.ContentRootPath);
    }

    /// <summary>Absolute path of the documents folder.</summary>
    public string Root { get; }

    public async Task<SavedFile> SaveAsync(string folder, string fileName, Stream content, CancellationToken cancellationToken)
    {
        var directory = Resolve(folder);
        Directory.CreateDirectory(directory);
        var temp = Path.Combine(directory, $".upload-{Guid.NewGuid():N}.tmp");
        try
        {
            long size;
            string sha256;
            await using (var target = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                size = 0;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    size += read;
                }

                sha256 = Convert.ToHexStringLower(hash.GetHashAndReset());
            }

            var finalName = MoveToFreeName(temp, directory, fileName);
            return new SavedFile(Relative(Path.Combine(directory, finalName)), size, sha256);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public string CreateFolder(string parent, string name)
    {
        var directory = Resolve(parent);
        Directory.CreateDirectory(directory);
        for (var attempt = 1; attempt <= MaxNameAttempts; attempt++)
        {
            var path = Path.Combine(directory, attempt == 1 ? name : $"{name} ({attempt})");
            if (!Directory.Exists(path) && !File.Exists(path))
            {
                Directory.CreateDirectory(path);
                return Relative(path);
            }
        }

        throw new IOException($"No free folder name for {name}.");
    }

    public void DeleteEmptyFolder(string folder)
    {
        var path = Resolve(folder);
        if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
        {
            Directory.Delete(path);
        }
    }

    public Stream OpenRead(string storedPath) =>
        new FileStream(Resolve(storedPath), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);

    public void Delete(string storedPath)
    {
        var path = Resolve(storedPath);
        if (Directory.Exists(Path.GetDirectoryName(path)))
        {
            File.Delete(path);
        }
    }

    /// <summary>Moves the temporary file to the first free name; never overwrites.</summary>
    private static string MoveToFreeName(string temp, string directory, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var attempt = 1; attempt <= MaxNameAttempts; attempt++)
        {
            var name = attempt == 1 ? fileName : $"{stem} ({attempt}){extension}";
            try
            {
                File.Move(temp, Path.Combine(directory, name), overwrite: false);
                return name;
            }
            catch (IOException) when (File.Exists(Path.Combine(directory, name)))
            {
                // taken, try the next name
            }
        }

        throw new IOException($"No free file name for {fileName}.");
    }

    private string Resolve(string relativePath)
    {
        var root = Path.TrimEndingDirectorySeparator(Root);
        var full = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? full
            : throw new ArgumentException("The path leaves the documents folder.", nameof(relativePath));
    }

    private string Relative(string fullPath) =>
        Path.GetRelativePath(Root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
}
