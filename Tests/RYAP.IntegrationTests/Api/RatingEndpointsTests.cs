using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.IntegrationTests.Api;

public sealed class RatingEndpointsTests : IAsyncLifetime
{
    private readonly RyapFactory factory = new();
    private HttpClient client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => client = await BrowserAsync();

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
        using var otherBrowser = await BrowserAsync();

        using var first = await client.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(5), Token);
        using var second = await otherBrowser.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(0), Token);

        (await second.Content.ReadFromJsonAsync<JokeRating>(Token)).ShouldBe(new JokeRating(2, 2.5));
    }

    [Fact]
    public async Task Rate_RefusesACallerThatNeverLoadedAPage()
    {
        var jokeId = await FirstJokeIdAsync();
        using var script = factory.CreateClient();

        using var response = await script.PutAsJsonAsync(Paths.Rating(jokeId), new RatingRequest(5), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull()
            .Single(j => j.Id == jokeId).Rating.ShouldBe(JokeRating.None);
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

    /// <summary>A browser that has opened the home page, as a reader would before rating.</summary>
    private async Task<HttpClient> BrowserAsync()
    {
        var browser = factory.CreateClient();
        using var page = await browser.GetAsync("/", Token);
        page.EnsureSuccessStatusCode();

        return browser;
    }

    private async Task<int> FirstJokeIdAsync() =>
        (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull()[0].Id;
}
