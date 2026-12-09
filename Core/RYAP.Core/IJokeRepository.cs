namespace RYAP.Core;

public interface IJokeRepository
{
    Task<IReadOnlyList<Joke>> GetApprovedAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PendingJoke>> GetSubmittedAsync(CancellationToken cancellationToken);

    Task<SubmissionOutcome> SubmitAsync(
        Contribution contribution, DateTime nowUtc, CancellationToken cancellationToken);

    Task<bool> SetStatusAsync(
        int jokeId, JokeStatus status, DateTime nowUtc, CancellationToken cancellationToken);
}
