namespace RYAP.Core;

/// <summary>
/// What the UI needs. The server implements it over the repository (for prerendering);
/// the WebAssembly client implements it over HTTP.
/// </summary>
public interface IJokeService
{
    Task<IReadOnlyList<Joke>> GetShuffledJokesAsync(CancellationToken cancellationToken);

    Task<ContributionResult> ContributeAsync(
        Contribution contribution, CancellationToken cancellationToken);

    /// <summary>The current visitor's ratings, by joke id.</summary>
    Task<IReadOnlyDictionary<int, int>> GetMyRatingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Rates a joke for the current visitor. Returns the joke's new rating, or null when it
    /// couldn't be saved.
    /// </summary>
    Task<JokeRating?> RateAsync(int jokeId, int stars, CancellationToken cancellationToken);
}
