using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.IntegrationTests.Api;

public sealed class RatingEndpointsTests : IAsyncLifetime
{
    private readonly RyapFactory factory = new();
    private HttpClient client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        client = factory.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task MyRatings_IsEmptyBeforeRating()
    {
        var mine = await client.GetFromJsonAsync<Dictionary<int, int>>(Paths.MyRatings, Token);

        mine.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task Rate_SavesTheRatingAndRemembersThisBrowser()
    {
        var jokeId = await FirstJokeIdAsync();

        using var response = await client.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(4), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JokeRating>(Token)).ShouldBe(new JokeRating(1, 4));
        var mine = await client.GetFromJsonAsync<Dictionary<int, int>>(Paths.MyRatings, Token);
        mine.ShouldNotBeNull().ShouldContainKeyAndValue(jokeId, 4);
        var jokes = await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token);
        jokes.ShouldNotBeNull().Single(j => j.Id == jokeId).Rating.ShouldBe(new JokeRating(1, 4));
    }

    [Fact]
    public async Task Rate_CountsTwoBrowsersAsTwoVoters()
    {
        var jokeId = await FirstJokeIdAsync();
        using var otherBrowser = factory.CreateClient();

        using var first = await client.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(5), Token);
        using var second = await otherBrowser.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(0), Token);

        (await second.Content.ReadFromJsonAsync<JokeRating>(Token)).ShouldBe(new JokeRating(2, 2.5));
    }

    [Theory]
    [InlineData(RatingRules.MinStars - 1)]
    [InlineData(RatingRules.MaxStars + 1)]
    public async Task Rate_RefusesStarsOutOfRange(int stars)
    {
        var jokeId = await FirstJokeIdAsync();

        using var response = await client.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(stars), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Rate_ReturnsNotFoundForAnUnknownJoke()
    {
        using var response = await client.PutAsJsonAsync(Paths.Rating(9999), new RatingRequest(3), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<int> FirstJokeIdAsync() =>
        (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull()[0].Id;
}
