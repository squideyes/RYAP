using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.Web.Contact;

/// <summary>Hands a Contact message to the email queue for the crew.</summary>
internal sealed class ServerContactService(ContactEmails emails) : IContactService
{
    public Task<ContactResult> SendAsync(ContactMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        // Something typed into the hidden field came from a bot: thank it and drop the message.
        if (!string.IsNullOrEmpty(message.Website))
            return Task.FromResult(ContactResult.Sent);

        if (!emails.CanSend)
            return Task.FromResult(ContactResult.Unavailable);

        return Task.FromResult(emails.Send(message.Name, message.Email, message.Message)
            ? ContactResult.Sent
            : ContactResult.Failed);
    }
}
