using Microsoft.Extensions.Options;
using RYAP.Core.Email;

namespace RYAP.Web.Notifications;

/// <summary>Passes a Contact page message to the crew, with the sender as the reply address.</summary>
internal sealed class ContactEmails(EmailQueue queue, IOptions<NotificationOptions> options)
{
    /// <summary>Whether there's anyone to pass a message to.</summary>
    public bool CanSend => options.Value.IsConfigured && !string.IsNullOrWhiteSpace(options.Value.To);

    /// <summary>Queues the message for the crew; false when emails are off or the queue is full.</summary>
    public bool Send(string name, string email, string message)
    {
        if (!CanSend)
            return false;

        var settings = options.Value;
        var values = new Dictionary<string, string>
        {
            [EmailTemplates.SenderName] = name.Trim(),
            [EmailTemplates.SenderEmail] = email.Trim(),
            [EmailTemplates.Message] = message.Trim(),
            [EmailTemplates.SiteUrl] = settings.SiteUrl?.AbsoluteUri ?? ""
        };

        return queue.TryEnqueue(new OutgoingEmail(
            EmailKind.Message, settings.To!, values, $"ryap-message-{Guid.NewGuid():N}", ReplyTo: email.Trim()));
    }
}
