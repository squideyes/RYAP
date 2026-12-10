using System.Globalization;
using System.Net;
using RYAP.Core;

namespace RYAP.Web.Notifications;

/// <summary>The email that tells the site's owner a joke is waiting, with approve/reject links.</summary>
internal static class NewJokeEmail
{
    public static EmailMessage Create(PendingJoke joke, NotificationOptions options, ModerationLinks links)
    {
        ArgumentNullException.ThrowIfNull(joke);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(links);

        if (!options.IsConfigured)
            throw new InvalidOperationException("New-joke emails aren't configured.");

        var approve = links.CreateUrl(options.SiteUrl!, new ModerationRequest(joke.Id, ModerationAction.Approve));
        var reject = links.CreateUrl(options.SiteUrl!, new ModerationRequest(joke.Id, ModerationAction.Reject));

        var author = OneLine($"{joke.AuthorName} ({joke.AuthorLocation})");
        var days = ModerationLinks.Lifetime.TotalDays.ToString(CultureInfo.InvariantCulture);

        var html = string.Create(CultureInfo.InvariantCulture, $"""
            <div style="font-family:Georgia,serif;font-size:16px;color:#1d1d1b">
              <p>Ahoy! {Encode(author)} sent in a joke:</p>
              <p style="font-size:18px"><b>Q:</b> {Encode(joke.Question)}<br><b>A:</b> {Encode(joke.Answer)}</p>
              <p>
                <a href="{Encode(approve.AbsoluteUri)}" style="display:inline-block;padding:8px 16px;background:#2e7d32;color:#fff;text-decoration:none;border-radius:4px">Approve</a>
                &nbsp;
                <a href="{Encode(reject.AbsoluteUri)}" style="display:inline-block;padding:8px 16px;background:#b8262c;color:#fff;text-decoration:none;border-radius:4px">Reject</a>
              </p>
              <p style="font-size:13px;color:#666">Each link asks you to confirm. They work for {days} days.</p>
            </div>
            """);

        var text = string.Create(CultureInfo.InvariantCulture, $"""
            Ahoy! {author} sent in a joke:

            Q: {OneLine(joke.Question)}
            A: {OneLine(joke.Answer)}

            Approve: {approve.AbsoluteUri}
            Reject:  {reject.AbsoluteUri}

            Each link asks you to confirm. They work for {days} days.
            """);

        return new EmailMessage(
            options.From!,
            options.To!,
            $"New joke from {author}",
            html,
            text,
            string.Create(CultureInfo.InvariantCulture, $"ryap-joke-{joke.Id}"));
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string OneLine(string value) => value.ReplaceLineEndings(" ");
}
