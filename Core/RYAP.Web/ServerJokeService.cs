using FluentValidation;
using RYAP.Core;
using RYAP.Web.Notifications;
using RYAP.Web.Ratings;

namespace RYAP.Web;

internal sealed partial class ServerJokeService(
    IJokeRepository repository,
    IValidator<Contribution> validator,
    IHttpContextAccessor httpContextAccessor,
    JokeEmails emails,
    VoterCookies voters,
    NetworkFingerprint networks,
    TimeProvider clock,
    ILogger<ServerJokeService> logger) : IJokeService
{
    private static readonly IReadOnlyDictionary<int, int> NoRatings = new Dictionary<int, int>();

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

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var receipt = await repository.SubmitAsync(contribution, nowUtc, cancellationToken);

        switch (receipt.Outcome)
        {
            case SubmissionOutcome.Saved:
                LogSaved(logger, receipt.JokeId);

                emails.Submitted(new PendingJoke(
                    receipt.JokeId ?? 0,
                    contribution.Question.Trim(),
                    contribution.Answer.Trim(),
                    contribution.Name.Trim(),
                    contribution.Location.Trim(),
                    contribution.Email.Trim(),
                    nowUtc));

                return ContributionResult.Accepted;

            case SubmissionOutcome.DuplicateQuestion:
                return ContributionResult.DuplicateQuestion;

            default:
                // Blocked authors are told it worked, so there's nothing to probe.
                LogBlocked(logger);
                return ContributionResult.Accepted;
        }
    }

    public async Task<IReadOnlyDictionary<int, int>> GetMyRatingsAsync(CancellationToken cancellationToken) =>
        voters.Read(httpContextAccessor.HttpContext) is { } voterId
            ? await repository.GetRatingsByVoterAsync(voterId, cancellationToken)
            : NoRatings;

    public async Task<JokeRating?> RateAsync(int jokeId, int stars, CancellationToken cancellationToken)
    {
        // No voter cookie means no page was loaded first (the endpoint turns that away).
        if (!RatingRules.IsValid(stars) || httpContextAccessor.HttpContext is not { } context
            || voters.Read(context) is not { } voterId)
        {
            return null;
        }

        return await repository.RateAsync(
            jokeId, voterId, networks.Of(context.Connection.RemoteIpAddress), stars,
            clock.GetUtcNow().UtcDateTime, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke {JokeId} contributed; awaiting approval")]
    private static partial void LogSaved(ILogger logger, int? jokeId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke contribution from a blocked author ignored")]
    private static partial void LogBlocked(ILogger logger);
}
