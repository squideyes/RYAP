using System.Globalization;

namespace RYAP.Core.Backups;

/// <summary>How backups are named (by the moment they were taken) and which ones have had their day.</summary>
public static class BackupNames
{
    private const string Prefix = "ryap-";
    private const string Suffix = ".zip";
    private const string Stamp = "yyyyMMdd'T'HHmmss'Z'";

    public static string For(DateTimeOffset takenAt) =>
        Prefix + takenAt.UtcDateTime.ToString(Stamp, CultureInfo.InvariantCulture) + Suffix;

    /// <summary>When a backup was taken, from its name; false for anything else in the bucket.</summary>
    public static bool TryParse(string name, out DateTimeOffset takenAt)
    {
        takenAt = default;

        if (name is null || !name.StartsWith(Prefix, StringComparison.Ordinal) || !name.EndsWith(Suffix, StringComparison.Ordinal))
            return false;

        var stamp = name[Prefix.Length..^Suffix.Length];

        if (!DateTime.TryParseExact(stamp, Stamp, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc))
        {
            return false;
        }

        takenAt = new DateTimeOffset(utc, TimeSpan.Zero);
        return true;
    }

    /// <summary>
    /// The backups older than <paramref name="keep"/>, never including the newest one, so a
    /// long gap between backups can't leave none at all. Names that aren't backups are left alone.
    /// </summary>
    public static IReadOnlyList<string> Expired(IEnumerable<string> names, DateTimeOffset now, TimeSpan keep)
    {
        ArgumentNullException.ThrowIfNull(names);

        var backups = names
            .Select(name => (Name: name, Ok: TryParse(name, out var takenAt), TakenAt: takenAt))
            .Where(b => b.Ok)
            .OrderByDescending(b => b.TakenAt)
            .ToList();

        return [.. backups.Skip(1).Where(b => now - b.TakenAt > keep).Select(b => b.Name)];
    }
}
