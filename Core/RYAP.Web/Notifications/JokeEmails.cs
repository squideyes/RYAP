using System.Globalization;
using Microsoft.Extensions.Options;
using RYAP.Core;
using RYAP.Core.Email;
using RYAP.Web.Crew;
using RYAP.Web.Tellers;

namespace RYAP.Web.Notifications;

/// <summary>Queues the emails a joke's journey calls for, with the values their templates use.</summary>
internal sealed class JokeEmails(
    EmailQueue queue, ModerationLinks links, ConfirmationLinks confirmations,
    IOptions<NotificationOptions> options, IOptions<CrewOptions> crew, TimeProvider clock)
{
    /// <summary>Whether emails go out at all; without them, addresses can't be confirmed.</summary>
    public bool CanSend => options.Value.IsConfigured;

    /// <summary>A joke was sent in from a confirmed address: tell the crew and thank the teller.</summary>
    public void Submitted(PendingJoke joke)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (!CanSend)
            return;

        TellCrew(joke);

        if (!string.IsNullOrWhiteSpace(joke.AuthorEmail))
        {
            queue.TryEnqueue(new OutgoingEmail(
                EmailKind.Received, joke.AuthorEmail,
                Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation),
                Key("received", joke.Id)));
        }
    }

    /// <summary>
    /// A joke was sent in from an address not yet confirmed: send its teller the link that
    /// confirms it. The crew hears about the joke once they've clicked it.
    /// </summary>
    public void ConfirmAddress(PendingJoke joke, int authorId)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (!CanSend || string.IsNullOrWhiteSpace(joke.AuthorEmail))
            return;

        var values = Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation);
        values[EmailTemplates.ConfirmUrl] =
            confirmations.CreateUrl(options.Value.SiteUrl!, new(authorId, joke.AuthorEmail)).AbsoluteUri;
        values[EmailTemplates.LinkDays] = ConfirmationLinks.Lifetime.TotalDays.ToString(CultureInfo.InvariantCulture);

        queue.TryEnqueue(new OutgoingEmail(EmailKind.ConfirmEmail, joke.AuthorEmail, values, Key("confirm", joke.Id)));
    }

    /// <summary>A teller confirmed their address: pass a joke that was waiting on it to the crew.</summary>
    public void Released(PendingJoke joke)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (CanSend)
            TellCrew(joke);
    }

    /// <summary>The crew approved or rejected a joke: tell its teller, if they left an address.</summary>
    public void Decided(ModeratedJoke joke, JokeStatus decision)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (!CanSend || string.IsNullOrWhiteSpace(joke.AuthorEmail)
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

    // Each crew member's email, with approve and reject links; none when the roster has no addresses.
    private void TellCrew(PendingJoke joke)
    {
        var settings = options.Value;
        var addresses = crew.Value.Addresses();

        if (addresses.Count == 0)
            return;

        var values = Values(joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation);
        values[EmailTemplates.ApproveUrl] = links.CreateUrl(settings.SiteUrl!, new(joke.Id, ModerationAction.Approve)).AbsoluteUri;
        values[EmailTemplates.RejectUrl] = links.CreateUrl(settings.SiteUrl!, new(joke.Id, ModerationAction.Reject)).AbsoluteUri;
        values[EmailTemplates.EditUrl] = new Uri(settings.SiteUrl!, $"crew/jokes/{joke.Id}").AbsoluteUri;
        values[EmailTemplates.LinkDays] = ModerationLinks.Lifetime.TotalDays.ToString(CultureInfo.InvariantCulture);

        for (var i = 0; i < addresses.Count; i++)
        {
            // The first member keeps the plain key, so a one-member crew's keys stay as they were.
            var key = i == 0 ? Key("joke", joke.Id) : string.Create(CultureInfo.InvariantCulture, $"{Key("joke", joke.Id)}-{i}");

            queue.TryEnqueue(new OutgoingEmail(EmailKind.NewJoke, addresses[i], values, key));
        }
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
