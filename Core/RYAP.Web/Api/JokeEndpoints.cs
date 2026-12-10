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

        jokes.MapGet("/my-ratings", GetMyRatingsAsync);

        jokes.MapPut("/{jokeId:int}/rating", RateAsync)
            .RequireRateLimiting(RatingPolicy);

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

    /// <summary>All approved jokes, in a fresh random order on every call.</summary>
    private static async Task<Ok<IReadOnlyList<Joke>>> GetJokesAsync(
        IJokeService jokes, CancellationToken cancellationToken) =>
        TypedResults.Ok(await jokes.GetShuffledJokesAsync(cancellationToken));

    /// <summary>
    /// Saves a visitor's joke as Submitted. It stays hidden until approved with
    /// <c>RYAP.Web jokes approve &lt;id&gt;</c>.
    /// </summary>
    private static async Task<Results<Accepted, ValidationProblem, Conflict<Microsoft.AspNetCore.Mvc.ProblemDetails>, ProblemHttpResult>> ContributeAsync(
        Contribution contribution,
        IValidator<Contribution> validator,
        IJokeService jokes,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(contribution, cancellationToken);

        if (!validation.IsValid)
            return TypedResults.ValidationProblem(validation.ToDictionary());

        return await jokes.ContributeAsync(contribution, cancellationToken) switch
        {
            ContributionResult.Accepted => TypedResults.Accepted((string?)null),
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
