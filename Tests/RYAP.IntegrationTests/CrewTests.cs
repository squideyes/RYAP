using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;
using RYAP.Web.Crew;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>The crew signs in with a name and password from the roster, then edits and decides jokes.</summary>
public sealed class CrewTests : IAsyncLifetime
{
    private const string UserName = "marie@example.com";
    private const string Password = "shiver-me-timbers";
    private const string Teller = "bluebeard@example.com";
    private const string Question = "Why did the pirate take up knitting?";
    private const string BetterQuestion = "Why did the pirate take up the knitting needles?";

    private readonly Outbox outbox = new();
    private readonly RyapFactory factory;
    private HttpClient client = null!;

    public CrewTests()
    {
        factory = new RyapFactory(configure: builder =>
        {
            builder.UseSetting("Crew:Members:0:UserName", UserName);
            builder.UseSetting("Crew:Members:0:DisplayName", "Marie");
            builder.UseSetting("Crew:Members:0:PasswordHash",
                new PasswordHasher<CrewMember>().HashPassword(new CrewMember(), Password));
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

    [Theory]
    [InlineData("/crew")]
    [InlineData("/crew/jokes/1")]
    [InlineData("/crew/emails")]
    public async Task CrewPages_SendStrangersToSignIn(string path)
    {
        using var stranger = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await stranger.GetAsync(path, Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location.ShouldNotBeNull().AbsolutePath.ShouldBe("/crew/login");
    }

    [Fact]
    public async Task SignIn_RefusesAWrongPassword()
    {
        var page = await SignInAsync("not-it");

        page.ShouldContain("don&#x27;t match any hand");
        (await client.GetStringAsync("/crew", Token)).ShouldContain("Who goes there?");
    }

    [Fact]
    public async Task SignIn_LetsTheCrewAboard()
    {
        var page = await SignInAsync(Password);

        page.ShouldContain("Ahoy, Marie");
        page.ShouldContain("Waitin&#x27; (0)");
    }

    [Fact]
    public async Task Crew_CanEditAndApproveAJoke()
    {
        await SignInAsync(Password);
        await ContributeAsync();
        await ConfirmAddressAsync();

        var list = await client.GetStringAsync("/crew", Token);
        list.ShouldContain(Question);
        var editUrl = $"/crew/jokes/{await WaitingJokeIdAsync()}";

        using var response = await client.SubmitAsync(editUrl, await client.GetStringAsync(editUrl, Token), "joke",
        [
            new("Form.Question", BetterQuestion),
            new("Form.Answer", "To make a yarn of it."),
            new("Form.AuthorName", "Captain Bluebeard"),
            new("Form.AuthorLocation", "Port Royal, Jamaica"),
            new("Form.TellAuthor", "true"),
            new("Form.Action", "approve")
        ], Token);

        (await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token)).ShouldContain("Stowed and set sailin");
        var published = await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token);
        published.ShouldNotBeNull().ShouldContain(j => j.Question == BetterQuestion);
        (await outbox.NextToAsync(Teller, Token)).Text.ShouldContain(BetterQuestion);
    }

    [Fact]
    public async Task Crew_CanRewordAnEmail()
    {
        await SignInAsync(Password);
        const string editor = "/crew/emails/confirmemail";

        using var response = await client.SubmitAsync(editor, await client.GetStringAsync(editor, Token), "email",
        [
            new("Form.Subject", "Got it, {{AuthorName}}"),
            new("Form.Body", "We'll read {{Question}} soon."),
            new("Form.Action", "save")
        ], Token);
        response.EnsureSuccessStatusCode();
        await ContributeAsync();

        var thanks = await outbox.NextToAsync(Teller, Token);

        thanks.Subject.ShouldBe("Got it, Captain Bluebeard");
        thanks.Text.ShouldBe($"We'll read {Question} soon.");
    }

    [Fact]
    public async Task EmailEditor_ShowsUnstowedWordingFormattedWithoutSavingIt()
    {
        await SignInAsync(Password);
        const string editor = "/crew/emails/received";

        using var response = await client.SubmitAsync(editor, await client.GetStringAsync(editor, Token), "email",
        [
            new("Form.Subject", "Ahoy {{AuthorName}}"),
            new("Form.Body", "**Arr**, {{AuthorName}}!"),
            new("Form.Go", "formatted")
        ], Token);
        var page = await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token);

        page.ShouldContain("<strong>Arr</strong>, Captain Bluebeard!");
        page.ShouldContain("Not stowed yet");
        using var scope = factory.Services.CreateScope();
        var templates = scope.ServiceProvider.GetRequiredService<RYAP.Core.Email.IEmailTemplateStore>();
        (await templates.IsCustomAsync(RYAP.Core.Email.EmailKind.Received, Token)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("/crew?show=approved&words=hide+boat", true)]
    [InlineData("/crew?show=approved&words=hide+boat&year=1999", false)]
    [InlineData("/crew?show=approved&words=hide+boat&rating=5", false)]
    [InlineData("/crew?show=rejected&words=hide+boat", false)]
    public async Task Jokes_FilterLikeTheVisitorsList(string path, bool showsIt)
    {
        await SignInAsync(Password);

        var page = await client.GetStringAsync(path, Token);

        page.Contains("Where did the pirate hide his boat?", StringComparison.Ordinal).ShouldBe(showsIt);
        page.ShouldNotContain("Why did the pirate go to Yale?");
    }

    [Fact]
    public async Task GoAshore_SignsOut()
    {
        var page = await SignInAsync(Password);

        using var response = await client.SubmitAsync("/crew/logout", page, "go-ashore", [], Token);
        response.EnsureSuccessStatusCode();

        (await client.GetStringAsync("/crew", Token)).ShouldContain("Who goes there?");
    }

    private async Task<string> SignInAsync(string password)
    {
        const string login = "/crew/login?ReturnUrl=%2Fcrew";

        using var response = await client.SubmitAsync(login, await client.GetStringAsync(login, Token), "come-aboard",
        [
            new("Form.UserName", UserName),
            new("Form.Password", password)
        ], Token);

        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token);
    }

    private async Task ContributeAsync()
    {
        using var response = await client.PostAsJsonAsync(Paths.Contributions, new Contribution
        {
            Email = Teller,
            Name = "Captain Bluebeard",
            Location = "Port Royal, Jamaica",
            Question = Question,
            Answer = "To make a yarn."
        }, Token);

        response.EnsureSuccessStatusCode();
    }

    // A new teller's joke waits unseen until they click the link in their confirm email.
    private async Task ConfirmAddressAsync()
    {
        var email = await outbox.NextToAsync(Teller, Token);
        var link = new Uri(email.Text.Split('\n').Select(line => line.Trim())
            .Single(line => line.Contains("/confirm?", StringComparison.Ordinal)));

        using var response = await client.SubmitAsync(
            link.PathAndQuery, await client.GetStringAsync(link, Token), "confirm", [], Token);

        (await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token)).ShouldContain("Aye, ye be confirmed!");
    }

    private async Task<int> WaitingJokeIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var jokes = await scope.ServiceProvider.GetRequiredService<IJokeRepository>().GetSubmittedAsync(Token);

        return jokes.ShouldHaveSingleItem().Id;
    }
}
