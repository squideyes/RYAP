using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.IntegrationTests.Api;

public sealed class SeenEndpointsTests : IAsyncDisposable
{
    private readonly RyapFactory factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    [Fact]
    public async Task Jokes_DealTheOnesThisBrowserHasSeenLast()
    {
        using var browser = factory.CreateClient();
        var jokes = await JokesAsync(browser);
        var seen = jokes.Take(jokes.Count - 3).Select(j => j.Id).ToHashSet();

        foreach (var id in seen)
        {
            using var response = await browser.PutAsync(Paths.Seen(id), content: null, Token);
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var dealt = await JokesAsync(browser);

        dealt.Take(3).ShouldAllBe(j => !seen.Contains(j.Id));
        dealt.Skip(3).ShouldAllBe(j => seen.Contains(j.Id));
    }

    [Fact]
    public async Task Seen_IsRememberedPerBrowser()
    {
        using var reader = factory.CreateClient();
        using var stranger = factory.CreateClient();
        var jokes = await JokesAsync(reader);

        foreach (var joke in jokes.Skip(1))
            (await reader.PutAsync(Paths.Seen(joke.Id), content: null, Token)).Dispose();

        (await JokesAsync(reader))[0].Id.ShouldBe(jokes[0].Id);
        (await JokesAsync(stranger)).Count.ShouldBe(jokes.Count);
    }

    [Fact]
    public async Task Seen_IgnoresAnIdTheCookieCantHold()
    {
        using var browser = factory.CreateClient(new() { HandleCookies = false });

        using var response = await browser.PutAsync(Paths.Seen(SeenJokes.MaxJokeId + 1), content: null, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    private static async Task<List<Joke>> JokesAsync(HttpClient browser) =>
        (await browser.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull();
}
