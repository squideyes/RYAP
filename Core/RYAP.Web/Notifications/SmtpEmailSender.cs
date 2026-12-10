using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace RYAP.Web.Notifications;

/// <summary>
/// Sends over plain SMTP, for local work against Mailpit (which Aspire runs, and which
/// catches every email for a look in its web inbox). Production uses Resend instead.
/// </summary>
internal sealed partial class SmtpEmailSender(
    IOptions<NotificationOptions> options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task<bool> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var server = options.Value.Smtp
            ?? throw new InvalidOperationException("No SMTP server is configured.");

        using var mime = new MimeMessage
        {
            Subject = message.Subject,
            Body = new BodyBuilder { HtmlBody = message.Html, TextBody = message.Text }.ToMessageBody()
        };

        mime.From.Add(MailboxAddress.Parse(message.From));
        mime.To.Add(MailboxAddress.Parse(message.To));

        if (message.ReplyTo is { Length: > 0 } replyTo)
            mime.ReplyTo.Add(MailboxAddress.Parse(replyTo));

        mime.MessageId = $"{message.IdempotencyKey}@ryap";

        using var client = new SmtpClient();

        try
        {
            await client.ConnectAsync(server.Host, server.Port, SecureSocketOptions.None, cancellationToken).ConfigureAwait(false);
            await client.SendAsync(new SendRequest(mime), cancellationToken).ConfigureAwait(false);
            await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (Exception ex) when (ex is SmtpCommandException or SmtpProtocolException or IOException
            or System.Net.Sockets.SocketException)
        {
            LogRefused(logger, ex, server.Authority);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SMTP server at {Server} didn't take an email")]
    private static partial void LogRefused(ILogger logger, Exception exception, string server);
}
