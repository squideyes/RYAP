using RYAP.Web.Backups;

namespace RYAP.Web.Admin;

/// <summary>
/// Takes a backup now, as the nightly one does, e.g. on the droplet:
/// <c>docker compose -p ryap exec web dotnet RYAP.Web.dll backup</c>.
/// </summary>
internal static class BackupCommand
{
    private const string Verb = "backup";

    public static bool Matches(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Verb, StringComparison.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(
        DatabaseBackup? backup, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);

        if (backup is null)
        {
            await output.WriteLineAsync(
                "Backups are off: set Backups:ServiceUrl, Bucket, AccessKey and SecretKey.".AsMemory(), cancellationToken);
            return 1;
        }

        var name = await backup.RunAsync(cancellationToken);
        await output.WriteLineAsync($"Backed up as {name}.".AsMemory(), cancellationToken);
        return 0;
    }
}
