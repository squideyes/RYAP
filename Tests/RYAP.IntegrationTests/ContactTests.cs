using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Web.Contact;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>The Contact page passes a message to the crew, who can reply straight to the sender.</summary>
public sealed class ContactTests : IAsyncLifetime
{
    private const string ContactPath = "/contact";
    private const string Crew = "crew@example.com";
    private const string Sender = "anne@example.com";
    private const string Message = "Me joke about the parrot has a typo in it.";
    private const string SentNote = "Yer bottle's away!";

    private readonly Outbox outbox = new();
    private readonly RyapFactory factory;
    private HttpClient client = null!;

    public ContactTests()
    {
        factory = new RyapFactory(configure: builder =>
        {
            builder.UseSetting("Notifications:To", Crew);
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
    public async Task Contact_PassesTheMessageToTheCrew()
    {
        var page = await SendAsync(Message);

        page.ShouldContain(SentNote);
        var email = await outbox.NextToAsync(Crew, Token);
        email.Subject.ShouldBe("A message in a bottle from Anne Bonny");
        email.Text.ShouldContain(Message);
        email.ReplyTo.ShouldBe(Sender);
    }

    [Fact]
    public async Task Contact_DropsWhatABotSends()
    {
        var page = await SendAsync("Buy cheap doubloons!", website: "https://spam.example");
        await SendAsync(Message);

        page.ShouldContain(SentNote);
        (await outbox.NextToAsync(Crew, Token)).Text.ShouldContain(Message);
    }

    [Fact]
    public async Task Contact_RefusesAMessageThatsTooShort()
    {
        var page = await SendAsync("Ahoy");

        page.ShouldContain("Your message should be 10 to 2,000 characters.");
        page.ShouldNotContain(SentNote);
    }

    [Fact]
    public async Task Contact_LimitsHowManyMessagesOneAddressSends()
    {
        for (var i = 0; i < ContactThrottle.MaxMessages; i++)
            await SendAsync($"{Message} ({i})");

        var page = await SendAsync(Message);

        page.ShouldContain("Ye&#x27;ve sent a few bottles already.");
    }

    private async Task<string> SendAsync(string message, string website = "")
    {
        using var response = await client.SubmitAsync(ContactPath, await client.GetStringAsync(ContactPath, Token), "contact",
        [
            new("Form.Name", "Anne Bonny"),
            new("Form.Email", Sender),
            new("Form.Message", message),
            new("Form.Website", website)
        ], Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(Token);
    }
}
