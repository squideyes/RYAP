namespace RYAP.Core;

/// <summary>
/// Narrows a list of jokes. Every part left unset lets every joke through.
/// <list type="bullet">
/// <item><see cref="Words"/>: each word must turn up in the question, the answer, or the
/// teller's name or home. Case doesn't matter, and a hyphen matches the dashes the jokes use
/// ("R-V" finds "R–V").</item>
/// <item><see cref="MinStars"/>: rated jokes whose crew average is at least this.</item>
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

        if (Unrated && joke.Rating.Count > 0)
            return false;

        if (MinStars is { } stars && (joke.Rating.Count == 0 || joke.Rating.Average < stars))
            return false;

        if (Year is { } year && joke.AddedOn.Year != year)
            return false;

        return string.IsNullOrWhiteSpace(Words) || Normalize(Words)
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
