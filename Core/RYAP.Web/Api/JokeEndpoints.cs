using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using RYAP.Core;

namespace RYAP.Web.Api;

internal static class JokeEndpoints
{
    public const string ContributionPolicy = "contributions";

    public static IEndpointRouteBuilder MapJokeEndpoints(this IEndpointRouteBuilder app)
    {
        var jokes = app.MapGroup("/api/v1/jokes").WithTags("Jokes");

        jokes.MapGet("/", GetJokesAsync);

        jokes.MapPost("/contributions", ContributeAsync)
            .RequireRateLimiting(ContributionPolicy);

        return app;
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
