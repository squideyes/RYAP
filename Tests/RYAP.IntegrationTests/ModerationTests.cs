using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.IntegrationTests;

/// <summary>A contribution emails the moderator, whose approve link puts the joke on the site.</summary>
public sealed partial class ModerationTests : IAsyncLifetime
{
    private const string Question = "Why did the pirate buy a new ship?";

    private readonly CapturingEmailSender outbox = new();
    private readonly RyapFactory factory;
    private HttpClient client = null!;

    public ModerationTests()
    {
        factory = new RyapFactory(configure: builder =>
        {
            builder.UseSetting("Notifications:To", "captain@example.com");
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
    public async Task ApproveLink_PutsTheJokeOnTheSite()
    {
        var email = await ContributeAndWaitForEmailAsync();
        var approve = LinkAfter(email.Text, "Approve:");

        var confirm = await client.GetStringAsync(approve, Token);
        confirm.ShouldContain("Approve this joke?");
        confirm.ShouldContain(Question);
        (await PublishedQuestionsAsync()).ShouldNotContain(Question);

        var done = await SubmitConfirmFormAsync(approve, confirm);

        done.ShouldContain("Approved!");
        (await PublishedQuestionsAsync()).ShouldContain(Question);
    }

    [Fact]
    public async Task RejectLink_KeepsTheJokeOffTheSite()
    {
        var email = await ContributeAndWaitForEmailAsync();
        var reject = LinkAfter(email.Text, "Reject:");

        var done = await SubmitConfirmFormAsync(reject, await client.GetStringAsync(reject, Token));

        done.ShouldContain("Rejected.");
        (await PublishedQuestionsAsync()).ShouldNotContain(Question);
    }

    [Fact]
    public async Task ABadLink_ChangesNothing()
    {
        var html = await client.GetStringAsync("/moderate?t=forged", Token);

        html.ShouldContain("that link be no good");
        html.ShouldNotContain("<form");
    }

    private async Task<EmailMessage> ContributeAndWaitForEmailAsync()
    {
        using var response = await client.PostAsJsonAsync(Paths.Contributions, new Contribution
        {
            Email = "bluebeard@example.com",
            Name = "Captain Bluebeard",
            Location = "Port Royal, Jamaica",
            Question = Question,
            Answer = "His old one was R–ecked."
        }, Token);

        response.EnsureSuccessStatusCode();

        return await outbox.NextAsync(TimeSpan.FromSeconds(10), Token);
    }

    private async Task<string> SubmitConfirmFormAsync(Uri link, string confirmPage)
    {
        using var form = new FormUrlEncodedContent(
        [
            new("_handler", "moderate"),
            new("__RequestVerificationToken", AntiforgeryToken().Match(confirmPage).Groups[1].Value)
        ]);

        using var response = await client.PostAsync(link, form, Token);

        return await response.EnsureSuccessStatusCode().Content.ReadAsStringAsync(Token);
    }

    private async Task<List<string>> PublishedQuestionsAsync() =>
        [.. (await client.GetFromJsonAsync<List<Joke>>(Paths.Jokes, Token)).ShouldNotBeNull().Select(j => j.Question)];

    private static Uri LinkAfter(string text, string label) =>
        new(text.Split('\n').Single(line => line.StartsWith(label, StringComparison.Ordinal))[label.Length..].Trim());

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly TaskCompletionSource<EmailMessage> next =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            next.TrySetResult(message);
            return Task.FromResult(true);
        }

        public Task<EmailMessage> NextAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
            next.Task.WaitAsync(timeout, cancellationToken);
    }
}
