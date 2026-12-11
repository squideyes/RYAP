namespace RYAP.Core;

/// <summary>
/// Which jokes a browser has already been shown, so the deck can put the ones it hasn't seen
/// first. Kept as a bit per joke id, written in URL-safe base64 for a cookie: a few hundred
/// jokes take well under a hundred characters.
/// </summary>
public static class SeenJokes
{
    /// <summary>The highest joke id remembered; the cookie never grows past about 2.7 KB.</summary>
    public const int MaxJokeId = 16_383;

    /// <summary>The ids in a cookie value; an empty set for a missing or garbled one.</summary>
    public static HashSet<int> Decode(string? value)
    {
        var seen = new HashSet<int>();

        if (string.IsNullOrEmpty(value) || value.Length > Base64Length(MaxJokeId / 8 + 1))
            return seen;

        byte[] bits;

        try
        {
            bits = Convert.FromBase64String(FromUrlSafe(value));
        }
        catch (FormatException)
        {
            return seen;
        }

        for (var i = 0; i < bits.Length; i++)
        {
            for (var bit = 0; bit < 8; bit++)
            {
                if ((bits[i] & (1 << bit)) != 0)
                    seen.Add(i * 8 + bit);
            }
        }

        seen.Remove(0);
        return seen;
    }

    /// <summary>The cookie value for these ids; ids outside 1 to <see cref="MaxJokeId"/> are left out.</summary>
    public static string Encode(IEnumerable<int> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var kept = ids.Where(IsRemembered).ToList();

        if (kept.Count == 0)
            return "";

        var bits = new byte[kept.Max() / 8 + 1];

        foreach (var id in kept)
            bits[id / 8] |= (byte)(1 << (id % 8));

        return Convert.ToBase64String(bits).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Whether an id fits in the cookie.</summary>
    public static bool IsRemembered(int jokeId) => jokeId is > 0 and <= MaxJokeId;

    /// <summary>
    /// The jokes with the unseen ones first, each group keeping the order it had. Once every
    /// joke has been seen, that's just the order given.
    /// </summary>
    public static IReadOnlyList<Joke> UnseenFirst(IReadOnlyList<Joke> jokes, IReadOnlySet<int> seen)
    {
        ArgumentNullException.ThrowIfNull(jokes);
        ArgumentNullException.ThrowIfNull(seen);

        return [.. jokes.Where(j => !seen.Contains(j.Id)), .. jokes.Where(j => seen.Contains(j.Id))];
    }

    private static string FromUrlSafe(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        return (base64.Length % 4) switch
        {
            2 => base64 + "==",
            3 => base64 + "=",
            _ => base64
        };
    }

    private static int Base64Length(int bytes) => (bytes + 2) / 3 * 4;
}
