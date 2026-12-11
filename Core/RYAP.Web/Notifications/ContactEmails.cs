using Microsoft.Extensions.Options;
using RYAP.Core.Email;
using RYAP.Web.Crew;

namespace RYAP.Web.Notifications;

/// <summary>Passes a Contact page message to the crew, with the sender as the reply address.</summary>
internal sealed class ContactEmails(EmailQueue queue, IOptions<NotificationOptions> options, IOptions<CrewOptions> crew)
{
    /// <summary>Whether there's anyone to pass a message to.</summary>
    public bool CanSend => options.Value.IsConfigured && crew.Value.Addresses().Count > 0;

    /// <summary>Queues the message for each crew member; false when emails are off or the queue is full.</summary>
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

        var key = $"ryap-message-{Guid.NewGuid():N}";
        var queued = true;

        foreach (var (address, i) in crew.Value.Addresses().Select((a, i) => (a, i)))
        {
            queued &= queue.TryEnqueue(new OutgoingEmail(
                EmailKind.Message, address, values, i == 0 ? key : $"{key}-{i}", ReplyTo: email.Trim()));
        }

        return queued;
    }
}
