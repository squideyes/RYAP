using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace RYAP.IntegrationTests;

/// <summary>How the site answers the proxy and monitors in front of it in production.</summary>
public sealed class HostingTests : IAsyncDisposable
{
    private const string Site = "ryouapirate.com";

    private readonly RyapFactory factory = new(configure: builder => builder.UseEnvironment("Production"));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => factory.DisposeAsync();

    [Fact]
    public async Task Alive_AnswersInProduction()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/alive", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(Token)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Health_StaysInDevelopment()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health", Token);

        response.StatusCode.ShouldNotBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(Site)]
    [InlineData("www." + Site)]
    public async Task Pages_AnswerTheSitesOwnNames(string host)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/alive");
        request.Headers.Host = host;

        using var response = await client.SendAsync(request, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Pages_RefuseAnyOtherName()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/alive");
        request.Headers.Host = "evil.example.com";

        using var response = await client.SendAsync(request, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
