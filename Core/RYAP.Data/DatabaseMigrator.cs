using System.Globalization;
using DbUp;
using DbUp.Engine.Output;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace RYAP.Data;

/// <summary>
/// Applies the embedded DbUp scripts. When an existing database has scripts pending,
/// it is first copied to "{file}.bak-{utc timestamp}" next to the original.
/// </summary>
public sealed partial class DatabaseMigrator(
    SqliteConnectionFactory connections, ILogger<DatabaseMigrator> logger, TimeProvider clock)
{
    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        // Checked before DbUp opens the file, which creates it.
        var hadData = HasData(connections.DataSource);

        var upgrader = DeployChanges.To
            .SqliteDatabase(connections.ConnectionString)
            .WithScriptsEmbeddedInAssembly(typeof(DatabaseMigrator).Assembly)
            .WithTransactionPerScript()
            .LogTo(new UpgradeLog(logger))
            .Build();

        var pending = upgrader.GetScriptsToExecute();

        if (pending.Count == 0)
        {
            LogUpToDate(logger);
            return;
        }

        if (hadData)
            await BackUpAsync(cancellationToken).ConfigureAwait(false);

        var result = upgrader.PerformUpgrade();

        if (!result.Successful)
            throw new InvalidOperationException(
                $"Database migration failed on script {result.ErrorScript?.Name}.", result.Error);

        LogMigrated(logger, pending.Count);
    }

    private static bool HasData(string file) =>
        !string.IsNullOrEmpty(file) && file != ":memory:" && File.Exists(file) && new FileInfo(file).Length > 0;

    private async Task BackUpAsync(CancellationToken cancellationToken)
    {
        var stamp = clock.GetUtcNow().ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture);
        var backupPath = $"{connections.DataSource}.bak-{stamp}";

        await using var source = await connections.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var target = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = backupPath, Pooling = false }.ToString());

        await target.OpenAsync(cancellationToken).ConfigureAwait(false);
        source.BackupDatabase(target);

        LogBackedUp(logger, backupPath);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database is up to date")]
    private static partial void LogUpToDate(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied {ScriptCount} migration script(s)")]
    private static partial void LogMigrated(ILogger logger, int scriptCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Backed up database to {BackupPath} before migrating")]
    private static partial void LogBackedUp(ILogger logger, string backupPath);

    private sealed class UpgradeLog(ILogger logger) : IUpgradeLog
    {
#pragma warning disable CA1848, CA2254 // DbUp supplies its own composite-format templates.
        public void LogTrace(string format, params object[] args) => logger.LogTrace(format, args);
        public void LogDebug(string format, params object[] args) => logger.LogDebug(format, args);
        public void LogInformation(string format, params object[] args) => logger.LogInformation(format, args);
        public void LogWarning(string format, params object[] args) => logger.LogWarning(format, args);
        public void LogError(string format, params object[] args) => logger.LogError(format, args);
        public void LogError(Exception ex, string format, params object[] args) => logger.LogError(ex, format, args);
#pragma warning restore CA1848, CA2254
    }
}
