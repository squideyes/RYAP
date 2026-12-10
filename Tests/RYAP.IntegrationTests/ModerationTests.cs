using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>
/// A contribution emails the crew and thanks the teller; the crew's approve link puts the
/// joke on the site and tells the teller so.
/// </summary>
public sealed class ModerationTests : IAsyncLifetime
{
    private const string Crew = "captain@example.com";
    private const string Teller = "bluebeard@example.com";
    private const string Question = "Why did the pirate buy a new ship?";

    private readonly Outbox outbox = new();
    private readonly RyapFactory factory;
    private HttpClient client = null!;

    public ModerationTests()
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
    public async Task Contribution_ThanksTheTeller()
    {
        await ContributeAsync();

        var thanks = await outbox.NextToAsync(Teller, Token);

        thanks.Text.ShouldContain(Question);
        thanks.Subject.ShouldNotContain("{{");
    }

    [Fact]
    public async Task ApproveLink_PutsTheJokeOnTheSiteAndTellsTheTeller()
    {
        await ContributeAsync();
        var approve = LinkAfter((await outbox.NextToAsync(Crew, Token)).Text, "Approve:");

        var confirm = await client.GetStringAsync(approve, Token);
        confirm.ShouldContain("Approve this joke?");
        confirm.ShouldContain(Question);
        (await PublishedQuestionsAsync()).ShouldNotContain(Question);

        var done = await ConfirmAsync(approve, confirm);

        done.ShouldContain("Approved!");
        (await PublishedQuestionsAsync()).ShouldContain(Question);
        await outbox.NextToAsync(Teller, Token);
        (await outbox.NextToAsync(Teller, Token)).Text.ShouldContain(Question);
    }

    [Fact]
    public async Task RejectLink_KeepsTheJokeOffTheSite()
    {
        await ContributeAsync();
        var reject = LinkAfter((await outbox.NextToAsync(Crew, Token)).Text, "Reject:");

        var done = await ConfirmAsync(reject, await client.GetStringAsync(reject, Token));

        done.ShouldContain("Keelhauled!");
        (await PublishedQuestionsAsync()).ShouldNotContain(Question);
    }

    [Fact]
    public async Task ABadLink_ChangesNothing()
    {
        var html = await client.GetStringAsync("/moderate?t=forged", Token);

        html.ShouldContain("that link be no good");
        html.ShouldNotContain("<form");
    }

    private async Task ContributeAsync()
    {
        using var response = await client.PostAsJsonAsync(Paths.Contributions, new Contribution
        {
            Email = Teller,
            Name = "Captain Bluebeard",
            Location = "Port Royal, Jamaica",
            Question = Question,
            Answer = "His old one was R–ecked."
        }, Token);

        response.EnsureSuccessStatusCode();
    }

    private async Task<string> ConfirmAsync(Uri link, string confirmPage)
    {
        using var response = await client.SubmitAsync(link.PathAndQuery, confirmPage, "moderate", [], Token);

        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token);
    }

    private async Task<List<string>> PublishedQuestionsAsync() =>
        [.. (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull().Select(j => j.Question)];

    private static Uri LinkAfter(string text, string label) =>
        new(text.Split('\n').Single(line => line.StartsWith(label, StringComparison.Ordinal))[label.Length..].Trim());
}
