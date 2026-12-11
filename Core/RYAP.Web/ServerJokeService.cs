using FluentValidation;
using RYAP.Core;
using RYAP.Web.Notifications;
using RYAP.Web.Ratings;
using RYAP.Web.Seen;
using RYAP.Web.Tellers;

namespace RYAP.Web;

internal sealed partial class ServerJokeService(
    IJokeRepository repository,
    IValidator<Contribution> validator,
    IHttpContextAccessor httpContextAccessor,
    JokeEmails emails,
    VoterCookies voters,
    TellerCookies tellers,
    NetworkFingerprint networks,
    TimeProvider clock,
    ILogger<ServerJokeService> logger) : IJokeService
{
    private static readonly IReadOnlyDictionary<int, int> NoRatings = new Dictionary<int, int>();

    public async Task<IReadOnlyList<Joke>> GetShuffledJokesAsync(CancellationToken cancellationToken)
    {
        Joke[] jokes = [.. await repository.GetApprovedAsync(cancellationToken)];

        Random.Shared.Shuffle(jokes);

        return SeenJokes.UnseenFirst(jokes, SeenCookies.Read(httpContextAccessor.HttpContext));
    }

    public Task MarkSeenAsync(int jokeId, CancellationToken cancellationToken)
    {
        if (httpContextAccessor.HttpContext is { } context)
            SeenCookies.Add(context, jokeId);

        return Task.CompletedTask;
    }

    public async Task<ContributionResult> ContributeAsync(
        Contribution contribution, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contribution);

        contribution = contribution.Tidied();

        if (!(await validator.ValidateAsync(contribution, cancellationToken)).IsValid)
            return ContributionResult.Invalid;

        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var receipt = await repository.SubmitAsync(contribution, nowUtc, cancellationToken);

        if (receipt.Outcome == SubmissionOutcome.DuplicateQuestion)
            return ContributionResult.DuplicateQuestion;

        if (httpContextAccessor.HttpContext is { } context)
            tellers.Remember(context, new Teller(contribution.Email, contribution.Name, contribution.Location));

        if (receipt.Outcome != SubmissionOutcome.Saved)
        {
            // Blocked authors are told it worked, so there's nothing to probe.
            LogBlocked(logger);
            return ContributionResult.Accepted;
        }

        var joke = new PendingJoke(
            receipt.JokeId ?? 0, contribution.Question, contribution.Answer, contribution.Name,
            contribution.Location, contribution.Email, nowUtc);

        if (!receipt.EmailConfirmed && receipt.AuthorId is { } authorId)
        {
            if (emails.CanSend)
            {
                LogHeld(logger, receipt.JokeId);
                emails.ConfirmAddress(joke, authorId);
                return ContributionResult.ConfirmEmail;
            }

            // Without email there's no way to confirm an address, so it's taken on trust.
            await repository.ConfirmEmailAsync(authorId, contribution.Email, nowUtc, cancellationToken);
        }

        LogSaved(logger, receipt.JokeId);
        emails.Submitted(joke);

        return ContributionResult.Accepted;
    }

    public Task<Teller?> GetTellerAsync(CancellationToken cancellationToken) =>
        Task.FromResult(tellers.Read(httpContextAccessor.HttpContext));

    public Task ForgetTellerAsync(CancellationToken cancellationToken)
    {
        if (httpContextAccessor.HttpContext is { } context)
            TellerCookies.Forget(context);

        return Task.CompletedTask;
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke {JokeId} contributed; held until its teller confirms their address")]
    private static partial void LogHeld(ILogger logger, int? jokeId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Joke contribution from a blocked author ignored")]
    private static partial void LogBlocked(ILogger logger);
}
