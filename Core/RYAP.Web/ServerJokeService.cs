using FluentValidation;
using RYAP.Core;

namespace RYAP.Web;

internal sealed partial class ServerJokeService(
    IJokeRepository repository,
    IValidator<Contribution> validator,
    TimeProvider clock,
    ILogger<ServerJokeService> logger) : IJokeService
{
    public async Task<IReadOnlyList<Joke>> GetShuffledJokesAsync(CancellationToken cancellationToken)
    {
        Joke[] jokes = [.. await repository.GetApprovedAsync(cancellationToken)];

        Random.Shared.Shuffle(jokes);

        return jokes;
    }

    public async Task<ContributionResult> ContributeAsync(
        Contribution contribution, CancellationToken cancellationToken)
    {
        if (!(await validator.ValidateAsync(contribution, cancellationToken)).IsValid)
            return ContributionResult.Invalid;

        var outcome = await repository.SubmitAsync(
            contribution, clock.GetUtcNow().UtcDateTime, cancellationToken);

        switch (outcome)
        {
            case SubmissionOutcome.Saved:
                LogSaved(logger);
                return ContributionResult.Accepted;

            case SubmissionOutcome.DuplicateQuestion:
                return ContributionResult.DuplicateQuestion;

            default:
                // Blocked authors are told it worked, so there's nothing to probe.
                LogBlocked(logger);
                return ContributionResult.Accepted;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke contribution saved; awaiting approval")]
    private static partial void LogSaved(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke contribution from a blocked author ignored")]
    private static partial void LogBlocked(ILogger logger);
}
