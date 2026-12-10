using Microsoft.AspNetCore.DataProtection;
using RYAP.Core;
using RYAP.Web.Notifications;

namespace RYAP.UnitTests.Web;

public sealed class NewJokeEmailTests
{
    private const string Moderator = "captain@example.com";
    private const string Sender = "R-You A Pirate <ahoy@example.com>";

    private static readonly PendingJoke Joke = new(
        76, "Why <b>did</b> the pirate?", "Because R–easons.", Contributions.Name, Contributions.Location,
        Contributions.Email, TestClock.DefaultNow.UtcDateTime);

    private readonly ModerationLinks links = new(new EphemeralDataProtectionProvider(), TimeProvider.System);

    private static NotificationOptions Configured => new()
    {
        To = Moderator,
        From = Sender,
        ResendApiKey = "re_test",
        SiteUrl = new Uri("https://ryouapirate.com/")
    };

    [Fact]
    public void Create_AddressesTheModerator()
    {
        var email = NewJokeEmail.Create(Joke, Configured, links);

        email.To.ShouldBe(Moderator);
        email.From.ShouldBe(Sender);
        email.Subject.ShouldBe($"New joke from {Contributions.Name} ({Contributions.Location})");
        email.IdempotencyKey.ShouldBe("ryap-joke-76");
    }

    [Fact]
    public void Create_LinksToApproveAndRejectThisJoke()
    {
        var email = NewJokeEmail.Create(Joke, Configured, links);

        var tokens = email.Text.Split('\n')
            .Where(line => line.Contains("/moderate?t=", StringComparison.Ordinal))
            .Select(line => Uri.UnescapeDataString(line[(line.IndexOf("?t=", StringComparison.Ordinal) + 3)..].Trim()))
            .ToList();

        tokens.Select(links.Read).ShouldBe(
        [
            new ModerationRequest(76, ModerationAction.Approve),
            new ModerationRequest(76, ModerationAction.Reject)
        ]);
    }

    [Fact]
    public void Create_EncodesTheJokeInTheHtml()
    {
        var email = NewJokeEmail.Create(Joke, Configured, links);

        email.Html.ShouldContain("Why &lt;b&gt;did&lt;/b&gt; the pirate?");
        email.Html.ShouldNotContain("<b>did</b>");
        email.Text.ShouldContain("Q: Why <b>did</b> the pirate?");
    }

    [Fact]
    public void Create_RefusesWhenEmailIsNotConfigured()
    {
        Should.Throw<InvalidOperationException>(() => NewJokeEmail.Create(Joke, new NotificationOptions(), links));
    }
}
