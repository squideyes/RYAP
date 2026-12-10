namespace RYAP.Core;

/// <summary>
/// Narrows a list of jokes to those holding every word someone typed, found anywhere in the
/// question, the answer, or the teller's name or home. Case doesn't matter, and a hyphen
/// matches the dashes the jokes use ("R-V" finds "R–V").
/// </summary>
public static class JokeFilter
{
    private static readonly char[] Dashes = ['‐', '‑', '‒', '–', '—', '−'];

    public static bool Matches(Joke joke, string? filter)
    {
        ArgumentNullException.ThrowIfNull(joke);

        if (string.IsNullOrWhiteSpace(filter))
            return true;

        return Normalize(filter)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .All(word => Holds(joke.Question, word) || Holds(joke.Answer, word)
                || Holds(joke.AuthorName, word) || Holds(joke.AuthorLocation, word));
    }

    private static bool Holds(string text, string word) =>
        Normalize(text).Contains(word, StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string text)
    {
        foreach (var dash in Dashes)
            text = text.Replace(dash, '-');

        return text;
    }
}
