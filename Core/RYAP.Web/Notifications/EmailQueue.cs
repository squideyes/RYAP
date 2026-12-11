using System.Threading.Channels;

namespace RYAP.Web.Notifications;

/// <summary>
/// Hands emails to <see cref="EmailNotifier"/>, so nobody waits on a mail server. Anything
/// still queued when the app stops is dropped; the joke itself is already saved.
/// </summary>
internal sealed class EmailQueue
{
    private readonly Channel<OutgoingEmail> channel = Channel.CreateBounded<OutgoingEmail>(
        new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public bool TryEnqueue(OutgoingEmail email) => channel.Writer.TryWrite(email);

    /// <summary>Takes the next email if one is waiting, without waiting for one.</summary>
    public bool TryDequeue(out OutgoingEmail email) => channel.Reader.TryRead(out email!);

    public IAsyncEnumerable<OutgoingEmail> ReadAllAsync(CancellationToken cancellationToken) =>
        channel.Reader.ReadAllAsync(cancellationToken);
}
