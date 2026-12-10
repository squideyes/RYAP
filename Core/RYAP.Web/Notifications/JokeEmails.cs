using System.Globalization;
using Microsoft.Extensions.Options;
using RYAP.Core;
using RYAP.Core.Email;

namespace RYAP.Web.Notifications;

/// <summary>Queues the emails a joke's journey calls for, with the values their templates use.</summary>
internal sealed class JokeEmails(
    EmailQueue queue, ModerationLinks links, IOptions<NotificationOptions> options, TimeProvider clock)
{
    /// <summary>A joke was sent in: tell the crew (with approve and reject links) and thank the teller.</summary>
    public void Submitted(PendingJoke joke)
    {
        ArgumentNullException.ThrowIfNull(joke);

        var settings = options.Value;

        if (!settings.IsConfigured)
            return;

        if (!string.IsNullOrWhiteSpace(settings.To))
        {
            var values = Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation);
            values[EmailTemplates.ApproveUrl] = links.CreateUrl(settings.SiteUrl!, new(joke.Id, ModerationAction.Approve)).AbsoluteUri;
            values[EmailTemplates.RejectUrl] = links.CreateUrl(settings.SiteUrl!, new(joke.Id, ModerationAction.Reject)).AbsoluteUri;
            values[EmailTemplates.EditUrl] = new Uri(settings.SiteUrl!, $"crew/jokes/{joke.Id}").AbsoluteUri;
            values[EmailTemplates.LinkDays] = ModerationLinks.Lifetime.TotalDays.ToString(CultureInfo.InvariantCulture);

            queue.TryEnqueue(new OutgoingEmail(EmailKind.NewJoke, settings.To, values, Key("joke", joke.Id)));
        }

        if (!string.IsNullOrWhiteSpace(joke.AuthorEmail))
        {
            queue.TryEnqueue(new OutgoingEmail(
                EmailKind.Received, joke.AuthorEmail,
                Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation),
                Key("received", joke.Id)));
        }
    }

    /// <summary>The crew approved or rejected a joke: tell its teller, if they left an address.</summary>
    public void Decided(ModeratedJoke joke, JokeStatus decision)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (!options.Value.IsConfigured || string.IsNullOrWhiteSpace(joke.AuthorEmail)
            || decision is not (JokeStatus.Approved or JokeStatus.Rejected))
        {
            return;
        }

        var kind = decision == JokeStatus.Approved ? EmailKind.Approved : EmailKind.Rejected;

        // A joke can be decided more than once, so each decision's email is its own.
        var key = string.Create(CultureInfo.InvariantCulture,
            $"{Key(kind.ToString().ToLowerInvariant(), joke.Id)}-{clock.GetUtcNow().ToUnixTimeSeconds()}");

        queue.TryEnqueue(new OutgoingEmail(
            kind, joke.AuthorEmail, Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation), key));
    }

    private Dictionary<string, string> Values(string question, string answer, string name, string location) => new()
    {
        [EmailTemplates.AuthorName] = name,
        [EmailTemplates.AuthorLocation] = location,
        [EmailTemplates.Question] = question,
        [EmailTemplates.Answer] = answer,
        [EmailTemplates.SiteUrl] = options.Value.SiteUrl?.AbsoluteUri ?? ""
    };

    private static string Key(string what, int jokeId) =>
        string.Create(CultureInfo.InvariantCulture, $"ryap-{what}-{jokeId}");
}
