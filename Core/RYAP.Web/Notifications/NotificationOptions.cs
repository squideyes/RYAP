namespace RYAP.Web.Notifications;

/// <summary>
/// Who hears about what, and how mail goes out. Emails stay off until From, SiteUrl and a
/// way to send are set: a Resend key in production (an app secret, never in appsettings.json),
/// or the Mailpit server Aspire runs locally.
/// </summary>
internal sealed class NotificationOptions
{
    public const string Section = "Notifications";

    /// <summary>The crew's address, for new jokes. Without it, only tellers get emails.</summary>
    public string? To { get; set; }

    /// <summary>The sender, on a domain verified with Resend.</summary>
    public string? From { get; set; }

    public string? ResendApiKey { get; set; }

    /// <summary>An SMTP server to use instead of Resend (Mailpit, locally).</summary>
    public Uri? Smtp { get; set; }

    /// <summary>The public address of the site, for links in emails.</summary>
    public Uri? SiteUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(From)
        && SiteUrl is { IsAbsoluteUri: true }
        && (Smtp is not null || !string.IsNullOrWhiteSpace(ResendApiKey));
}
