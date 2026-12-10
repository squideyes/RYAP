namespace RYAP.Core;

public interface IJokeRepository
{
    Task<IReadOnlyList<Joke>> GetApprovedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PendingJoke>> GetSubmittedAsync(CancellationToken cancellationToken);

    Task<ModeratedJoke?> FindAsync(int jokeId, CancellationToken cancellationToken);

    /// <summary>Every joke, whatever its status, newest first.</summary>
    Task<IReadOnlyList<ModeratedJoke>> GetForModerationAsync(CancellationToken cancellationToken);

    /// <summary>Saves a moderator's changes to a joke and its teller's name and home.</summary>
    Task<EditOutcome> UpdateAsync(JokeEdit edit, DateTime nowUtc, CancellationToken cancellationToken);

    Task<SubmissionReceipt> SubmitAsync(
        Contribution contribution, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Marks a teller's address confirmed and hands back the jokes that were waiting on it.
    /// Null when there's no teller with that id and address, or they're blocked.
    /// </summary>
    Task<EmailConfirmation?> ConfirmEmailAsync(
        int authorId, string email, DateTime nowUtc, CancellationToken cancellationToken);

    Task<bool> SetStatusAsync(
        int jokeId, JokeStatus status, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Records (or replaces) one voter's rating of an approved joke. At most
    /// <see cref="RatingRules.MaxVotersPerNetwork"/> voters from one network count: a new one
    /// past that replaces the network's oldest vote. Returns the joke's new rating, or null
    /// when there's no approved joke with that id.
    /// </summary>
    Task<JokeRating?> RateAsync(
        int jokeId, string voterId, string? networkId, int stars, DateTime nowUtc,
        CancellationToken cancellationToken);

    /// <summary>Every rating one voter has given, by joke id.</summary>
    Task<IReadOnlyDictionary<int, int>> GetRatingsByVoterAsync(
        string voterId, CancellationToken cancellationToken);
}
