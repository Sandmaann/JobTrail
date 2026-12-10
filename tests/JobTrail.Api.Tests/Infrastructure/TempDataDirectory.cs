using Microsoft.Data.Sqlite;

namespace JobTrail.Api.Tests.Infrastructure;

/// <summary>A fresh, empty data directory that is deleted afterwards.</summary>
public sealed class TempDataDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("jobtrail-test-").FullName;

    public string DatabaseFile => System.IO.Path.Combine(Path, "jobtrail.db");

    public void Dispose()
    {
        // Pooled connections keep the file open on Windows.
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Best effort; the OS cleans the temp folder eventually.
        }
    }
}
