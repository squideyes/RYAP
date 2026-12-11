using Microsoft.Extensions.Options;
using RYAP.Core.Backups;
using RYAP.Data;
using RYAP.Data.Backups;

namespace RYAP.Web.Backups;

/// <summary>Takes one backup, sends it to the store, and clears out the ones past their keep.</summary>
internal sealed partial class DatabaseBackup(
    SqliteConnectionFactory database,
    IBackupStore store,
    IOptions<BackupOptions> options,
    TimeProvider clock,
    ILogger<DatabaseBackup> logger)
{
    /// <summary>Backs up now; returns the backup's name.</summary>
    public async Task<string> RunAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var name = BackupNames.For(now);
        var templates = Path.Combine(Path.GetDirectoryName(database.DataSource)!, "email-templates");

        using (var zip = new MemoryStream())
        {
            await BackupArchive.WriteAsync(database, templates, zip, cancellationToken);
            zip.Position = 0;

            await store.UploadAsync(name, zip, cancellationToken);
            LogBackedUp(logger, name, zip.Length);
        }

        var keep = TimeSpan.FromDays(Math.Max(1, options.Value.KeepDays));

        foreach (var expired in BackupNames.Expired(await store.ListAsync(cancellationToken), now, keep))
        {
            await store.DeleteAsync(expired, cancellationToken);
            LogDeleted(logger, expired);
        }

        return name;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Backed up the database as {BackupName} ({Bytes} bytes)")]
    private static partial void LogBackedUp(ILogger logger, string backupName, long bytes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted old backup {BackupName}")]
    private static partial void LogDeleted(ILogger logger, string backupName);
}
