using System.Globalization;

namespace RYAP.IntegrationTests;

internal static class Paths
{
    public const string Jokes = "/api/v1/jokes";
    public const string Contributions = "/api/v1/jokes/contributions";
    public const string MyRatings = "/api/v1/jokes/my-ratings";
    public const string Teller = "/api/v1/jokes/teller";
    public const string Messages = "/api/v1/messages";

    /// <summary>The 75 jokes from 2016 plus the 53 added in December 2026.</summary>
    public const int SeededJokeCount = 128;

    public static string Rating(int jokeId) =>
        string.Create(CultureInfo.InvariantCulture, $"/api/v1/jokes/{jokeId}/rating");

    public static string Seen(int jokeId) =>
        string.Create(CultureInfo.InvariantCulture, $"/api/v1/jokes/{jokeId}/seen");
}
