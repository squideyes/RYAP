using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests.Api;

/// <summary>The Contact sheet's endpoint passes a message to the crew, who can reply straight to the sender.</summary>
public sealed class ContactEndpointsTests : IAsyncLifetime
{
    private const string Crew = "crew@example.com";
    private const string Sender = "anne@example.com";
    private const string Words = "Me joke about the parrot has a typo in it.";
    private const int MessagesPerHour = 3;

    private readonly Outbox outbox = new();
    private readonly RyapFactory factory;
    private HttpClient client = null!;

    public ContactEndpointsTests()
    {
        factory = new RyapFactory(configure: builder =>
        {
            builder.UseSetting("Crew:Members:0:UserName", Crew);
            builder.UseSetting("Notifications:From", "R-You A Pirate <ahoy@example.com>");
            builder.UseSetting("Notifications:ResendApiKey", "re_test");
            builder.UseSetting("Notifications:SiteUrl", "http://localhost/");
            builder.ConfigureTestServices(services => services.AddScoped<IEmailSender>(_ => outbox));
        });
    }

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
    public async Task Send_PassesTheMessageToTheCrew()
    {
        using var response = await SendAsync(Message(Words));

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var email = await outbox.NextToAsync(Crew, Token);
        email.Subject.ShouldBe("A message in a bottle from Anne Bonny");
        email.Text.ShouldContain(Words);
        email.ReplyTo.ShouldBe(Sender);
    }

    [Fact]
    public async Task Send_DropsWhatABotSends()
    {
        var spam = Message("Buy cheap doubloons, matey!");
        spam.Website = "https://spam.example";

        using var bot = await SendAsync(spam);
        using var person = await SendAsync(Message(Words));

        bot.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await outbox.NextToAsync(Crew, Token)).Text.ShouldContain(Words);
    }

    [Fact]
    public async Task Send_RefusesAMessageThatsTooShort()
    {
        using var response = await SendAsync(Message("Ahoy"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Send_LimitsHowManyMessagesOneAddressSends()
    {
        for (var i = 0; i < MessagesPerHour; i++)
            (await SendAsync(Message($"{Words} ({i})"))).Dispose();

        using var response = await SendAsync(Message(Words));

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Send_SaysSoWhenEmailIsOff()
    {
        await using var quiet = new RyapFactory();
        using var quietClient = quiet.CreateClient();

        using var response = await quietClient.PostAsJsonAsync(Paths.Messages, Message(Words), Token);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    private Task<HttpResponseMessage> SendAsync(ContactMessage message) =>
        client.PostAsJsonAsync(Paths.Messages, message, Token);

    private static ContactMessage Message(string words) => new()
    {
        Name = "Anne Bonny",
        Email = Sender,
        Message = words
    };
}
