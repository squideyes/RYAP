namespace RYAP.Core;

public interface IJokeRepository
{
    Task<IReadOnlyList<Joke>> GetApprovedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PendingJoke>> GetSubmittedAsync(CancellationToken cancellationToken);

    Task<ModeratedJoke?> FindAsync(int jokeId, CancellationToken cancellationToken);

    Task<SubmissionReceipt> SubmitAsync(
        Contribution contribution, DateTime nowUtc, CancellationToken cancellationToken);

    Task<bool> SetStatusAsync(
        int jokeId, JokeStatus status, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Records (or replaces) one voter's rating of an approved joke. Returns the joke's new
    /// rating, or null when there's no approved joke with that id.
    /// </summary>
    Task<JokeRating?> RateAsync(
        int jokeId, string voterId, int stars, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Every rating one voter has given, by joke id.</summary>
    Task<IReadOnlyDictionary<int, int>> GetRatingsByVoterAsync(
        string voterId, CancellationToken cancellationToken);
}
