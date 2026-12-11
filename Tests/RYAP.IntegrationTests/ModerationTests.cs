using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>
/// A new teller confirms their address by a link; their joke then goes to the crew, whose
/// approve link puts it on the site and tells the teller so.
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
    public async Task Contribution_AsksANewTellerToConfirmTheirAddress()
    {
        var reply = await ContributeAsync();

        reply.ConfirmEmail.ShouldBeTrue();
        var email = await outbox.NextToAsync(Teller, Token);
        email.Subject.ShouldBe("Confirm yer address, matey");
        email.Text.ShouldContain(Question);
        ConfirmLink(email.Text).AbsolutePath.ShouldBe("/confirm");
    }

    [Fact]
    public async Task ConfirmLink_SendsTheHeldJokeToTheCrew()
    {
        await ContributeAsync();
        var link = ConfirmLink((await outbox.NextToAsync(Teller, Token)).Text);

        var page = await client.GetStringAsync(link, Token);
        page.ShouldContain("Confirm yer address?");
        page.ShouldContain(Teller);

        var done = await SubmitAsync(link, page, "confirm");

        done.ShouldContain("Aye, ye be confirmed!");
        (await outbox.NextToAsync(Crew, Token)).Text.ShouldContain(Question);
    }

    [Fact]
    public async Task Contribution_FromAConfirmedTeller_GoesStraightToTheCrewAndThanksThem()
    {
        await ContributeAndConfirmAsync();
        await outbox.NextToAsync(Crew, Token);

        var reply = await ContributeAsync("Why did the pirate blush");

        reply.ConfirmEmail.ShouldBeFalse();
        (await outbox.NextToAsync(Crew, Token)).Text.ShouldContain("Why did the pirate blush?");
        var thanks = await outbox.NextToAsync(Teller, Token);
        thanks.Subject.ShouldNotContain("{{");
        thanks.Text.ShouldContain("Why did the pirate blush?");
    }

    [Fact]
    public async Task ABadConfirmLink_ChangesNothing()
    {
        var html = await client.GetStringAsync("/confirm?t=forged", Token);

        html.ShouldContain("that link be no good");
        html.ShouldNotContain("<form");
    }

    [Fact]
    public async Task ApproveLink_PutsTheJokeOnTheSiteAndTellsTheTeller()
    {
        await ContributeAndConfirmAsync();
        var approve = LinkAfter((await outbox.NextToAsync(Crew, Token)).Text, "Set it sailin':");

        var confirm = await client.GetStringAsync(approve, Token);
        confirm.ShouldContain("Approve this joke?");
        confirm.ShouldContain(Question);
        (await PublishedQuestionsAsync()).ShouldNotContain(Question);

        var done = await ConfirmAsync(approve, confirm);

        done.ShouldContain("Approved!");
        (await PublishedQuestionsAsync()).ShouldContain(Question);
        (await outbox.NextToAsync(Teller, Token)).Text.ShouldContain(Question);
    }

    [Fact]
    public async Task RejectLink_KeepsTheJokeOffTheSite()
    {
        await ContributeAndConfirmAsync();
        var reject = LinkAfter((await outbox.NextToAsync(Crew, Token)).Text, "Keelhaul it:");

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

    private async Task<ContributionReply> ContributeAsync(string question = Question)
    {
        using var response = await client.PostAsJsonAsync(Paths.Contributions, new Contribution
        {
            Email = Teller,
            Name = "Captain Bluebeard",
            Location = "Port Royal, Jamaica",
            Question = question,
            Answer = "His old one was R–ecked."
        }, Token);

        return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<ContributionReply>(Token))
            .ShouldNotBeNull();
    }

    // A new teller's joke reaches the crew once they click the link in their confirm email.
    private async Task ContributeAndConfirmAsync()
    {
        await ContributeAsync();
        var link = ConfirmLink((await outbox.NextToAsync(Teller, Token)).Text);

        await SubmitAsync(link, await client.GetStringAsync(link, Token), "confirm");
    }

    private static Uri ConfirmLink(string text) =>
        new(text.Split('\n').Select(line => line.Trim()).Single(line => line.Contains("/confirm?", StringComparison.Ordinal)));

    private Task<string> ConfirmAsync(Uri link, string confirmPage) => SubmitAsync(link, confirmPage, "moderate");

    private async Task<string> SubmitAsync(Uri link, string page, string form)
    {
        using var response = await client.SubmitAsync(link.PathAndQuery, page, form, [], Token);

        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token);
    }

    private async Task<List<string>> PublishedQuestionsAsync() =>
        [.. (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull().Select(j => j.Question)];

    private static Uri LinkAfter(string text, string label) =>
        new(text.Split('\n').Single(line => line.StartsWith(label, StringComparison.Ordinal))[label.Length..].Trim());
}
