using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.Web.Client.Services;

public sealed class HttpJokeService(HttpClient http) : IJokeService
{
    public const string JokesPath = "api/v1/jokes";
    public const string ContributionsPath = "api/v1/jokes/contributions";
    public const string MyRatingsPath = "api/v1/jokes/my-ratings";

    public static string RatingPath(int jokeId) =>
        string.Create(CultureInfo.InvariantCulture, $"api/v1/jokes/{jokeId}/rating");

    public async Task<IReadOnlyList<Joke>> GetShuffledJokesAsync(CancellationToken cancellationToken) =>
        await http.GetFromJsonAsync<List<Joke>>(JokesPath, cancellationToken) ?? [];

    public async Task<ContributionResult> ContributeAsync(
        Contribution contribution, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(ContributionsPath, contribution, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.Accepted => ContributionResult.Accepted,
                HttpStatusCode.Conflict => ContributionResult.DuplicateQuestion,
                HttpStatusCode.BadRequest => ContributionResult.Invalid,
                _ => ContributionResult.Failed
            };
        }
        catch (HttpRequestException)
        {
            return ContributionResult.Failed;
        }
    }

    public async Task<IReadOnlyDictionary<int, int>> GetMyRatingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await http.GetFromJsonAsync<Dictionary<int, int>>(MyRatingsPath, cancellationToken) ?? [];
        }
        catch (HttpRequestException)
        {
            return new Dictionary<int, int>();
        }
    }

    public async Task<JokeRating?> RateAsync(int jokeId, int stars, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PutAsJsonAsync(
                RatingPath(jokeId), new RatingRequest(stars), cancellationToken);

            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<JokeRating>(cancellationToken)
                : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}
