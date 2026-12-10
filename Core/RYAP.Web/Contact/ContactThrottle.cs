using System.Collections.Concurrent;

namespace RYAP.Web.Contact;

/// <summary>
/// A few Contact messages per address an hour, so nobody can fill the crew's inbox.
/// </summary>
internal sealed class ContactThrottle(TimeProvider clock)
{
    public const int MaxMessages = 3;
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private const int PruneAbove = 1_000;

    private readonly ConcurrentDictionary<string, (int Sent, DateTimeOffset Since)> senders = new();

    /// <summary>Counts a message from this address; false when it has sent its share for now.</summary>
    public bool TryTake(string address)
    {
        var now = clock.GetUtcNow();

        if (senders.Count > PruneAbove)
            Prune(now);

        var entry = senders.AddOrUpdate(address,
            _ => (1, now),
            (_, entry) => now - entry.Since >= Window ? (1, now) : (entry.Sent + 1, entry.Since));

        return entry.Sent <= MaxMessages;
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (var (address, entry) in senders)
        {
            if (now - entry.Since >= Window)
                senders.TryRemove(address, out _);
        }
    }
}
