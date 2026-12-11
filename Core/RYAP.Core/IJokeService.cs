namespace RYAP.Core;

/// <summary>
/// What the UI needs. The server implements it over the repository (for prerendering);
/// the WebAssembly client implements it over HTTP.
/// </summary>
public interface IJokeService
{
    /// <summary>The approved jokes, shuffled, with the ones this browser hasn't been shown first.</summary>
    Task<IReadOnlyList<Joke>> GetShuffledJokesAsync(CancellationToken cancellationToken);

    /// <summary>Remembers that this browser has been shown a joke, so it goes to the back next visit.</summary>
    Task MarkSeenAsync(int jokeId, CancellationToken cancellationToken);

    Task<ContributionResult> ContributeAsync(
        Contribution contribution, CancellationToken cancellationToken);

    /// <summary>Who last sent a joke from this browser, or null when nobody has (or they asked to be forgotten).</summary>
    Task<Teller?> GetTellerAsync(CancellationToken cancellationToken);

    /// <summary>Stops this browser remembering who sent its last joke.</summary>
    Task ForgetTellerAsync(CancellationToken cancellationToken);

    /// <summary>The current visitor's ratings, by joke id.</summary>
    Task<IReadOnlyDictionary<int, int>> GetMyRatingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Rates a joke for the current visitor. Returns the joke's new rating, or null when it
    /// couldn't be saved.
    /// </summary>
    Task<JokeRating?> RateAsync(int jokeId, int stars, CancellationToken cancellationToken);
}
