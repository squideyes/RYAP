using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using RYAP.Core;

namespace RYAP.IntegrationTests.Api;

public sealed class JokeEndpointsTests : IAsyncLifetime
{
    private const string NewQuestion = "Why are pirates called pirates?";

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
    public async Task GetJokes_ReturnsEverySeededJoke()
    {
        var jokes = await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token);

        jokes.ShouldNotBeNull().Count.ShouldBe(Paths.SeededJokeCount);
    }

    [Fact]
    public async Task Contribute_AcceptsAJokeButKeepsItHidden()
    {
        using var response = await client.PostAsJsonAsync(Paths.Contributions, Valid(NewQuestion), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var jokes = await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token);
        jokes.ShouldNotBeNull().ShouldNotContain(j => j.Question == NewQuestion);
    }

    [Fact]
    public async Task Contribute_ReturnsConflictForASetupWeHave()
    {
        using var response = await client.PostAsJsonAsync(
            Paths.Contributions, Valid("Where did the pirate hide his boat?"), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Token);
        problem.ShouldNotBeNull().Title.ShouldBe("Duplicate joke");
    }

    [Fact]
    public async Task Contribute_ReturnsValidationProblemsForBadInput()
    {
        var contribution = Valid(NewQuestion);
        contribution.Email = "nope";

        using var response = await client.PostAsJsonAsync(Paths.Contributions, contribution, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        problem.ShouldNotBeNull().Errors.ShouldContainKey(nameof(Contribution.Email));
    }

    [Fact]
    public async Task Contribute_RefusesAHomePortThatIsNotTownAndRegion()
    {
        var contribution = Valid(NewQuestion);
        contribution.Location = "The Seven Seas";

        using var response = await client.PostAsJsonAsync(Paths.Contributions, contribution, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Token);
        problem.ShouldNotBeNull().Errors.ShouldContainKey(nameof(Contribution.Location));
    }

    [Fact]
    public async Task Teller_IsRememberedAfterAJokeUntilForgotten()
    {
        using (var before = await client.GetAsync(Paths.Teller, Token))
            before.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var contribution = Valid(NewQuestion);
        contribution.Location = "  Port Royal ,Jamaica ";
        using (var sent = await client.PostAsJsonAsync(Paths.Contributions, contribution, Token))
            sent.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var teller = await client.GetFromJsonAsync<Teller>(Paths.Teller, Token);
        teller.ShouldBe(new Teller("bluebeard@example.com", "Captain Bluebeard", "Port Royal, Jamaica"));

        using (var forgot = await client.DeleteAsync(Paths.Teller, Token))
            forgot.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var after = await client.GetAsync(Paths.Teller, Token);
        after.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Contribute_IsRateLimited()
    {
        await using var limited = new RyapFactory(contributionPermitLimit: 1);
        using var limitedClient = limited.CreateClient();

        using var first = await limitedClient.PostAsJsonAsync(Paths.Contributions, Valid(NewQuestion), Token);
        using var second = await limitedClient.PostAsJsonAsync(Paths.Contributions, Valid("Why did the pirate cross the road?"), Token);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task UnknownApiPath_IsAPlain404NotTheHtmlPage()
    {
        using var response = await client.GetAsync("/api/v1/treasure", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(Token)).ShouldNotContain("walked the plank");
    }

    private static Contribution Valid(string question) => new()
    {
        Email = "bluebeard@example.com",
        Name = "Captain Bluebeard",
        Location = "Port Royal, Jamaica",
        Question = question,
        Answer = "Because they just ARRR."
    };
}
