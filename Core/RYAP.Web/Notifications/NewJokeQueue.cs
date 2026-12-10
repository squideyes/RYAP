using System.Threading.Channels;
using RYAP.Core;

namespace RYAP.Web.Notifications;

/// <summary>
/// Hands new jokes to <see cref="NewJokeNotifier"/>, so a contributor never waits on email.
/// Anything still queued when the app stops is dropped; the joke itself is already saved.
/// </summary>
internal sealed class NewJokeQueue
{
    private readonly Channel<PendingJoke> channel = Channel.CreateBounded<PendingJoke>(
        new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public bool TryEnqueue(PendingJoke joke) => channel.Writer.TryWrite(joke);

    public IAsyncEnumerable<PendingJoke> ReadAllAsync(CancellationToken cancellationToken) =>
        channel.Reader.ReadAllAsync(cancellationToken);
}
