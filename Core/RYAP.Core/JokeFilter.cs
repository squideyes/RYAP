namespace RYAP.Core;

/// <summary>
/// Narrows a list of jokes. Every part left unset lets every joke through.
/// <list type="bullet">
/// <item><see cref="Words"/>: each word must turn up in the question, the answer, or the
/// teller's name or home. Case doesn't matter, and a hyphen matches the dashes the jokes use
/// ("R-V" finds "R–V").</item>
/// <item><see cref="MinStars"/>: rated jokes whose visitors' average is at least this.</item>
/// <item><see cref="Unrated"/>: only jokes nobody has rated yet.</item>
/// <item><see cref="Year"/>: jokes added that year.</item>
/// </list>
/// </summary>
public sealed record JokeFilter
{
    private static readonly char[] Dashes = ['‐', '‑', '‒', '–', '—', '−'];

    public string? Words { get; init; }

    public int? MinStars { get; init; }

    public bool Unrated { get; init; }

    public int? Year { get; init; }

    public bool IsEmpty => string.IsNullOrWhiteSpace(Words) && MinStars is null && !Unrated && Year is null;

    public bool Matches(Joke joke)
    {
        ArgumentNullException.ThrowIfNull(joke);

        return Matches(joke.Rating, joke.AddedOn, joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation);
    }

    /// <summary>The same test for a joke in the crew's quarters, whatever its status.</summary>
    public bool Matches(ModeratedJoke joke)
    {
        ArgumentNullException.ThrowIfNull(joke);

        return Matches(joke.Rating, joke.AddedOn, joke.Question, joke.Answer, joke.AuthorName, joke.AuthorLocation);
    }

    private bool Matches(JokeRating rating, DateOnly addedOn, params ReadOnlySpan<string> fields)
    {
        if (Unrated && rating.Count > 0)
            return false;

        if (MinStars is { } stars && (rating.Count == 0 || rating.Average < stars))
            return false;

        if (Year is { } year && addedOn.Year != year)
            return false;

        if (string.IsNullOrWhiteSpace(Words))
            return true;

        foreach (var word in Normalize(Words).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var found = false;

            foreach (var field in fields)
                found |= Holds(field, word);

            if (!found)
                return false;
        }

        return true;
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
