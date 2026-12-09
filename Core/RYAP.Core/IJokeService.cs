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
}
