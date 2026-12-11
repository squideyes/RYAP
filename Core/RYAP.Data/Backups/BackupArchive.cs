using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace RYAP.Data.Backups;

/// <summary>
/// A zip of what the site can't rebuild: a consistent copy of the database (taken with
/// SQLite's online backup, so it's safe while the site runs) and the crew's own email wording.
/// The data-protection keys stay out: with them, anyone holding a backup could forge a crew sign-in.
/// </summary>
public static class BackupArchive
{
    public const string DatabaseEntry = "ryap.db";
    public const string TemplatesFolder = "email-templates/";

    public static async Task WriteAsync(
        SqliteConnectionFactory database, string templatesDirectory, Stream output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(output);

        var snapshot = Path.Combine(Path.GetTempPath(), $"ryap-backup-{Guid.NewGuid():N}.db");

        try
        {
            await SnapshotAsync(database, snapshot, cancellationToken).ConfigureAwait(false);

            await using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
            await zip.CreateEntryFromFileAsync(snapshot, DatabaseEntry, CompressionLevel.Optimal, cancellationToken)
                .ConfigureAwait(false);

            if (Directory.Exists(templatesDirectory))
            {
                foreach (var file in Directory.EnumerateFiles(templatesDirectory).Order(StringComparer.Ordinal))
                {
                    await zip.CreateEntryFromFileAsync(
                        file, TemplatesFolder + Path.GetFileName(file), CompressionLevel.Optimal, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(snapshot);
        }
    }

    private static async Task SnapshotAsync(SqliteConnectionFactory database, string path, CancellationToken cancellationToken)
    {
        await using var source = await database.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var target = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());

        await target.OpenAsync(cancellationToken).ConfigureAwait(false);
        source.BackupDatabase(target);
    }
}
