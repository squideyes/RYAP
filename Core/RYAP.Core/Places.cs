namespace RYAP.Core;

public static class Places
{
    /// <summary>
    /// "Drexel Hill, PA, US" becomes "Drexel Hill, PA": a closing two-letter country code is
    /// dropped when a town and region come before it. Anything else ("The Seven Seas",
    /// "Port Royal, Jamaica") is left as it is.
    /// </summary>
    public static string WithoutCountry(string location)
    {
        ArgumentNullException.ThrowIfNull(location);

        var parts = location.Split(',', StringSplitOptions.TrimEntries);

        if (parts.Length < 3 || parts[^1] is not { Length: 2 } code || !code.All(char.IsAsciiLetterUpper))
            return location;

        return string.Join(", ", parts[..^1]);
    }
}
