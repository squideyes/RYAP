using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.Web.Client.Services;

public sealed class HttpJokeService(HttpClient http) : IJokeService
{
    public const string JokesPath = "api/v1/jokes";
    public const string ContributionsPath = "api/v1/jokes/contributions";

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
}
