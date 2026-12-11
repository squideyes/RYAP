namespace RYAP.Web.Notifications;

internal interface IEmailSender
{
    /// <summary>Sends one email. Returns false (and logs why) when the provider refuses it.</summary>
    Task<bool> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
