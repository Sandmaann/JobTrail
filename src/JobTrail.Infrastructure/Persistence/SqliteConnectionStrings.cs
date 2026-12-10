using Microsoft.Data.Sqlite;

namespace JobTrail.Infrastructure.Persistence;

internal static class SqliteConnectionStrings
{
    public const string DatabaseFileName = "jobtrail.db";

    /// <summary>
    /// App and worker share one database file. Microsoft.Data.Sqlite retries on SQLITE_BUSY until the
    /// default timeout expires, which acts as the busy timeout.
    /// </summary>
    public static string ForDataDirectory(string dataDirectory) => new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(dataDirectory, DatabaseFileName),
        DefaultTimeout = 30,
        Pooling = true,
    }.ToString();
}
