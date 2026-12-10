using System.Threading.Channels;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>Stands in for the mail server, keeping every email the site sends.</summary>
internal sealed class Outbox : IEmailSender
{
    private readonly Channel<EmailMessage> sent = Channel.CreateUnbounded<EmailMessage>();
    private readonly List<EmailMessage> seen = [];

    public Task<bool> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        sent.Writer.TryWrite(message);
        return Task.FromResult(true);
    }

    /// <summary>The next email to this address, waiting up to ten seconds for it.</summary>
    public async Task<EmailMessage> NextToAsync(string to, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        if (seen.FirstOrDefault(m => m.To == to) is { } earlier)
        {
            seen.Remove(earlier);
            return earlier;
        }

        await foreach (var message in sent.Reader.ReadAllAsync(timeout.Token))
        {
            if (message.To == to)
                return message;

            seen.Add(message);
        }

        throw new InvalidOperationException($"No email to {to}.");
    }
}
