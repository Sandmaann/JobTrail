using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Storage;

/// <summary>The resolved, existing data directory (relative paths are resolved against the content root).</summary>
public sealed class DataDirectory
{
    public DataDirectory(IOptions<StorageOptions> options, IHostEnvironment environment)
    {
        Path = System.IO.Path.GetFullPath(options.Value.DataDirectory, environment.ContentRootPath);
        Directory.CreateDirectory(Path);
    }

    /// <summary>Absolute path of the data directory.</summary>
    public string Path { get; }

    /// <summary>Returns the absolute path of a file or folder inside the data directory.</summary>
    public string Combine(string relativePath) => System.IO.Path.Combine(Path, relativePath);
}
