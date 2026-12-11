using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using RYAP.Core;
using RYAP.Web.Ratings;

namespace RYAP.Web.Api;

internal static class JokeEndpoints
{
    public const string ContributionPolicy = "contributions";
    public const string RatingPolicy = "ratings";

    public static IEndpointRouteBuilder MapJokeEndpoints(this IEndpointRouteBuilder app)
    {
        var jokes = app.MapGroup("/api/v1/jokes").WithTags("Jokes");

        jokes.MapGet("/", GetJokesAsync);

        jokes.MapPost("/contributions", ContributeAsync)
            .RequireRateLimiting(ContributionPolicy);

        jokes.MapGet("/teller", GetTellerAsync);
        jokes.MapDelete("/teller", ForgetTellerAsync);

        jokes.MapGet("/my-ratings", GetMyRatingsAsync);

        jokes.MapPut("/{jokeId:int}/rating", RateAsync)
            .RequireRateLimiting(RatingPolicy);

        jokes.MapPut("/{jokeId:int}/seen", MarkSeenAsync);

        return app;
    }

    /// <summary>The ratings this browser has given, by joke id (empty until it rates one).</summary>
    private static async Task<Ok<IReadOnlyDictionary<int, int>>> GetMyRatingsAsync(
        IJokeService jokes, CancellationToken cancellationToken) =>
        TypedResults.Ok(await jokes.GetMyRatingsAsync(cancellationToken));

    /// <summary>
    /// Rates an approved joke 0 to 5 for this browser, replacing any earlier rating, and
    /// returns the joke's new average. Needs the <c>ryap-voter</c> cookie a page view hands
    /// out; without one it's refused (403).
    /// </summary>
    private static async Task<Results<Ok<JokeRating>, ValidationProblem, NotFound, ProblemHttpResult>> RateAsync(
        int jokeId,
        RatingRequest rating,
        IValidator<RatingRequest> validator,
        IJokeService jokes,
        VoterCookies voters,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(rating, cancellationToken);

        if (!validation.IsValid)
            return TypedResults.ValidationProblem(validation.ToDictionary());

        if (voters.Read(context) is null)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Load the page before rating",
                detail: "Ratings come from people reading the jokes, so a page has to be opened first.");
        }

        return await jokes.RateAsync(jokeId, rating.Stars, cancellationToken) is { } summary
            ? TypedResults.Ok(summary)
            : TypedResults.NotFound();
    }

    /// <summary>
    /// Remembers, in this browser's <c>ryap-seen</c> cookie, that it has been shown a joke, so
    /// later visits deal the ones it hasn't seen first. Ids past the cookie's limit are ignored.
    /// </summary>
    private static async Task<NoContent> MarkSeenAsync(int jokeId, IJokeService jokes, CancellationToken cancellationToken)
    {
        await jokes.MarkSeenAsync(jokeId, cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>All approved jokes, in a fresh random order on every call, the ones this browser hasn't seen first.</summary>
    private static async Task<Ok<IReadOnlyList<Joke>>> GetJokesAsync(
        IJokeService jokes, CancellationToken cancellationToken) =>
        TypedResults.Ok(await jokes.GetShuffledJokesAsync(cancellationToken));

    /// <summary>Who last sent a joke from this browser (from its <c>ryap-teller</c> cookie), or 204.</summary>
    private static async Task<Results<Ok<Teller>, NoContent>> GetTellerAsync(
        IJokeService jokes, CancellationToken cancellationToken) =>
        await jokes.GetTellerAsync(cancellationToken) is { } teller
            ? TypedResults.Ok(teller)
            : TypedResults.NoContent();

    /// <summary>Forgets who last sent a joke from this browser.</summary>
    private static async Task<NoContent> ForgetTellerAsync(IJokeService jokes, CancellationToken cancellationToken)
    {
        await jokes.ForgetTellerAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// Tidies a visitor's joke (trimmed, the setup ending in "?" and the zinger in "!") and
    /// saves it as Submitted. If its teller's address isn't confirmed yet, they're emailed a
    /// link to confirm it and the reply says so; the crew sees the joke once they click it.
    /// </summary>
    private static async Task<Results<Accepted<ContributionReply>, ValidationProblem, Conflict<Microsoft.AspNetCore.Mvc.ProblemDetails>, ProblemHttpResult>> ContributeAsync(
        Contribution contribution,
        IValidator<Contribution> validator,
        IJokeService jokes,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(contribution.Tidied(), cancellationToken);

        if (!validation.IsValid)
            return TypedResults.ValidationProblem(validation.ToDictionary());

        return await jokes.ContributeAsync(contribution, cancellationToken) switch
        {
            ContributionResult.Accepted => TypedResults.Accepted((string?)null, new ContributionReply(ConfirmEmail: false)),
            ContributionResult.ConfirmEmail => TypedResults.Accepted((string?)null, new ContributionReply(ConfirmEmail: true)),
            ContributionResult.DuplicateQuestion => TypedResults.Conflict(new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Title = "Duplicate joke",
                Detail = "A joke with that setup already exists.",
                Status = StatusCodes.Status409Conflict
            }),
            ContributionResult.Invalid => TypedResults.ValidationProblem(new Dictionary<string, string[]>()),
            _ => TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError)
        };
    }
}
