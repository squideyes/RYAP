using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;

namespace RYAP.IntegrationTests;

/// <summary>
/// The app sees visitors behind the droplet's proxy by their own addresses, and nobody else
/// can pick a new address by sending X-Forwarded-For. Each case allows one joke per address,
/// so a second joke shows whether the app took both requests for the same visitor.
/// </summary>
public sealed class ForwardedHeadersTests : IAsyncLifetime
{
    private const string PeerHeader = "X-Test-Peer";
    private const string DockerNetworks = "172.16.0.0/12";
    private const string Proxy = "172.18.0.2";
    private const string MappedProxy = "::ffff:172.18.0.2";
    private const string Stranger = "198.51.100.9";
    private const string Visitor = "203.0.113.7";
    private const string OtherVisitor = "203.0.113.8";

    private readonly RyapFactory factory = new(contributionPermitLimit: 1, configure: builder =>
    {
        builder.UseSetting("ForwardedHeaders:KnownNetworks:0", DockerNetworks);
        builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, PeerFromHeader>());
    });

    private HttpClient client = null!;
    private int jokeCount;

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

    [Theory]
    [InlineData(Proxy)]
    [InlineData(MappedProxy)]
    public async Task VisitorsBehindTheProxy_AreToldApart(string proxy)
    {
        using var first = await ContributeAsync(from: proxy, forwardedFor: Visitor);
        using var second = await ContributeAsync(from: proxy, forwardedFor: OtherVisitor);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        second.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task AVisitorBehindTheProxy_IsStillOneVisitor()
    {
        using var first = await ContributeAsync(from: Proxy, forwardedFor: Visitor);
        using var second = await ContributeAsync(from: Proxy, forwardedFor: Visitor);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task AVisitorCannotPoseAsSomeoneElse()
    {
        using var first = await ContributeAsync(from: Stranger, forwardedFor: Visitor);
        using var second = await ContributeAsync(from: Stranger, forwardedFor: OtherVisitor);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task OnlyTheAddressTheProxyAdded_Counts()
    {
        using var first = await ContributeAsync(from: Proxy, forwardedFor: $"{Visitor}, {OtherVisitor}");
        using var second = await ContributeAsync(from: Proxy, forwardedFor: $"{Stranger}, {OtherVisitor}");

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    private async Task<HttpResponseMessage> ContributeAsync(string from, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Paths.Contributions)
        {
            Content = JsonContent.Create(new Contribution
            {
                Email = "bluebeard@example.com",
                Name = "Captain Bluebeard",
                Location = "Port Royal, Jamaica",
                Question = $"Why did pirate number {++jokeCount} go to sea?",
                Answer = "Because they just ARRR."
            })
        };
        request.Headers.Add(PeerHeader, from);
        request.Headers.Add("X-Forwarded-For", forwardedFor);

        return await client.SendAsync(request, Token);
    }

    /// <summary>The test server has no real connection, so a header plays the part of the peer's address.</summary>
    private sealed class PeerFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Headers[PeerHeader] is [{ } peer])
                    context.Connection.RemoteIpAddress = IPAddress.Parse(peer);

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
