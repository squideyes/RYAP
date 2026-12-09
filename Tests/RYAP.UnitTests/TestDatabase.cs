using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RYAP.Data;

namespace RYAP.UnitTests;

/// <summary>A migrated, seeded SQLite file in a temp folder of its own.</summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private TestDatabase(string directory)
    {
        Directory = directory;
        Path = System.IO.Path.Combine(directory, "ryap.db");
        Connections = new SqliteConnectionFactory($"Data Source={Path}");
    }

    public string Directory { get; }

    public string Path { get; }

    public SqliteConnectionFactory Connections { get; }

    public static async Task<TestDatabase> CreateAsync(CancellationToken cancellationToken)
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ryap-tests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);

        var database = new TestDatabase(directory);
        await database.CreateMigrator(TestClock.Default).MigrateAsync(cancellationToken);

        return database;
    }

    public DatabaseMigrator CreateMigrator(TimeProvider clock) =>
        new(Connections, NullLogger<DatabaseMigrator>.Instance, clock);

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        System.IO.Directory.Delete(Directory, recursive: true);

        return ValueTask.CompletedTask;
    }
}
