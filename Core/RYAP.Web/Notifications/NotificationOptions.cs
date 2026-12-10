namespace RYAP.Web.Notifications;

/// <summary>
/// Where new-joke emails go and how they're sent. Emails stay off until To, ResendApiKey
/// and SiteUrl are all set (as app secrets, never in appsettings.json).
/// </summary>
internal sealed class NotificationOptions
{
    public const string Section = "Notifications";

    /// <summary>Who hears about new jokes, e.g. the site's owner.</summary>
    public string? To { get; set; }

    /// <summary>The sender, on a domain verified with Resend.</summary>
    public string? From { get; set; }

    public string? ResendApiKey { get; set; }

    /// <summary>The public address of the site, for the approve and reject links.</summary>
    public Uri? SiteUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(To)
        && !string.IsNullOrWhiteSpace(From)
        && !string.IsNullOrWhiteSpace(ResendApiKey)
        && SiteUrl is { IsAbsoluteUri: true };
}
