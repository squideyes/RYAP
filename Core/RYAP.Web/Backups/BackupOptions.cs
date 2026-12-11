namespace RYAP.Web.Backups;

/// <summary>
/// Where the nightly backup goes. Backups stay off until the bucket and its key are set
/// (app secrets in production, never appsettings.json).
/// </summary>
internal sealed class BackupOptions
{
    public const string Section = "Backups";

    /// <summary>The Spaces endpoint, e.g. https://nyc3.digitaloceanspaces.com.</summary>
    public Uri? ServiceUrl { get; set; }

    public string? Bucket { get; set; }

    /// <summary>Where in the bucket the backups go.</summary>
    public string Prefix { get; set; } = "backups/";

    public string? AccessKey { get; set; }

    public string? SecretKey { get; set; }

    /// <summary>When the nightly backup runs, in UTC (07:00 is 2 or 3 in the morning in Philadelphia).</summary>
    public TimeOnly TimeOfDayUtc { get; set; } = new(7, 0);

    /// <summary>How long backups are kept; the newest is kept however old it is.</summary>
    public int KeepDays { get; set; } = 30;

    public bool IsConfigured =>
        ServiceUrl is { IsAbsoluteUri: true }
        && !string.IsNullOrWhiteSpace(Bucket)
        && !string.IsNullOrWhiteSpace(AccessKey)
        && !string.IsNullOrWhiteSpace(SecretKey);
}
