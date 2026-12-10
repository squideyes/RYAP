using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RYAP.IntegrationTests;

public sealed class PagesTests : IAsyncLifetime
{
    private readonly RyapFactory factory = new();
    private HttpClient client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Home_PrerendersTheDeckWithNoSheetOpen()
    {
        var html = await client.GetStringAsync("/", Token);

        html.ShouldContain("How does a pirate go on vacation?");
        html.ShouldContain($"1 of {Paths.SeededJokeCount}");
        html.ShouldNotContain("role=\"dialog\"");
    }

    [Theory]
    [InlineData("/about", "whimsy")]
    [InlineData("/contribute", "Give us a joke, ya scurvy dog!")]
    [InlineData("/jokes", "Where did the pirate hide his boat?")]
    public async Task SheetAddress_PrerendersTheDeckWithThatSheetOpen(string path, string expected)
    {
        var html = await client.GetStringAsync(path, Token);

        html.ShouldContain("role=\"dialog\"");
        html.ShouldContain(expected);
        html.ShouldContain($"1 of {Paths.SeededJokeCount}");
    }

    [Theory]
    [InlineData("/Home/Index", "/")]
    [InlineData("/Home", "/")]
    [InlineData("/Home/Contribute", "/contribute")]
    [InlineData("/home/about", "/about")]
    public async Task OldMvcUrls_RedirectPermanently(string oldPath, string newPath)
    {
        using var response = await client.GetAsync(oldPath, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe(newPath);
    }

    [Fact]
    public async Task UnknownPath_ShowsTheNotFoundPage()
    {
        using var response = await client.GetAsync("/no-such-plank", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync(Token)).ShouldContain("walked the plank");
    }
}
