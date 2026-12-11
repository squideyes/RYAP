namespace RYAP.Core;

/// <summary>How a contribution's text is tidied before it's checked and saved.</summary>
public static class JokeText
{
    /// <summary>Trims the ends and squeezes each run of whitespace inside down to one space.</summary>
    public static string Clean(string? text) =>
        text is null ? "" : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>A setup is a question, so it ends with "?": one is added when it's missing.</summary>
    public static string Setup(string? text) => EndWith(text, '?');

    /// <summary>A zinger lands with a bang, so it ends with "!": one is added when it's missing.</summary>
    public static string Zinger(string? text) => EndWith(text, '!');

    /// <summary>"new york ,NY" becomes "new york, NY": each part trimmed, joined by a comma and a space.</summary>
    public static string Location(string? text) =>
        string.Join(", ", Clean(text).Split(',', StringSplitOptions.TrimEntries));

    // A stray closing full stop, comma, colon or semicolon gives way to the mark; an ellipsis stays.
    private static string EndWith(string? text, char mark)
    {
        var cleaned = Clean(text);

        if (cleaned.Length == 0 || cleaned[^1] == mark)
            return cleaned;

        var strays = cleaned[^1] is ',' or ';' or ':' || (cleaned[^1] == '.' && !cleaned.EndsWith("..", StringComparison.Ordinal));

        return (strays ? cleaned[..^1].TrimEnd() : cleaned) + mark;
    }
}
