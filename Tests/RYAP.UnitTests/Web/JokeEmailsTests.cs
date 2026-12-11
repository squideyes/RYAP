using RYAP.Core;
using RYAP.Core.Email;
using RYAP.Web.Crew;
using RYAP.Web.Notifications;
using RYAP.Web.Tellers;

namespace RYAP.UnitTests.Web;

public sealed class JokeEmailsTests
{
    private const int JokeId = 76;
    private const int AuthorId = 12;

    private static readonly PendingJoke Pending = new(
        JokeId, Contributions.Question, Contributions.Answer, Contributions.Name, Contributions.Location,
        Contributions.Email, TestClock.DefaultNow.UtcDateTime);

    private static readonly ModeratedJoke Moderated = new(
        JokeId, Contributions.Question, Contributions.Answer, Contributions.Name, Contributions.Location,
        Contributions.Email, DateOnly.FromDateTime(TestClock.DefaultNow.UtcDateTime), JokeStatus.Approved, JokeRating.None);

    private readonly TestServices services = new();

    [Fact]
    public void Submitted_GivesTheCrewLinksToApproveAndRejectThisJoke()
    {
        services.Emails.Submitted(Pending);

        var toCrew = services.Drain().Single(e => e.Kind == EmailKind.NewJoke);
        Token(toCrew.Values[EmailTemplates.ApproveUrl]).ShouldBe(new ModerationRequest(JokeId, ModerationAction.Approve));
        Token(toCrew.Values[EmailTemplates.RejectUrl]).ShouldBe(new ModerationRequest(JokeId, ModerationAction.Reject));
        toCrew.Values[EmailTemplates.EditUrl].ShouldBe($"{TestServices.Site}crew/jokes/{JokeId}");
        toCrew.IdempotencyKey.ShouldBe($"ryap-joke-{JokeId}");
    }

    [Fact]
    public void Submitted_TellsEveryCrewMember()
    {
        services.Roster.Members.Add(new CrewMember { UserName = TestServices.SecondMate });

        services.Emails.Submitted(Pending);

        services.Drain().Where(e => e.Kind == EmailKind.NewJoke).Select(e => (e.To, e.IdempotencyKey))
            .ShouldBe([(TestServices.Crew, $"ryap-joke-{JokeId}"), (TestServices.SecondMate, $"ryap-joke-{JokeId}-1")]);
    }

    [Fact]
    public void Submitted_SkipsTheCrewWhenNoCrewAddressIsSet()
    {
        services.Roster.Members.Clear();

        services.Emails.Submitted(Pending);

        services.Drain().ShouldHaveSingleItem().Kind.ShouldBe(EmailKind.Received);
    }

    [Fact]
    public void Submitted_SendsNothingWhenEmailIsOff()
    {
        services.Notifications.ResendApiKey = null;

        services.Emails.Submitted(Pending);

        services.Drain().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(JokeStatus.Approved, EmailKind.Approved)]
    [InlineData(JokeStatus.Rejected, EmailKind.Rejected)]
    public void Decided_TellsTheTeller(JokeStatus decision, EmailKind expected)
    {
        services.Emails.Decided(Moderated, decision);

        var email = services.Drain().ShouldHaveSingleItem();
        email.Kind.ShouldBe(expected);
        email.To.ShouldBe(Contributions.Email);
        email.Values[EmailTemplates.Answer].ShouldBe(Contributions.Answer);
    }

    [Fact]
    public void Decided_SkipsATellerWithNoAddress()
    {
        services.Emails.Decided(Moderated with { AuthorEmail = null }, JokeStatus.Approved);

        services.Drain().ShouldBeEmpty();
    }

    [Fact]
    public void Decided_SaysNothingWhenAJokeGoesBackToWaiting()
    {
        services.Emails.Decided(Moderated, JokeStatus.Submitted);

        services.Drain().ShouldBeEmpty();
    }

    private ModerationRequest? Token(string url) =>
        services.Links.Read(Uri.UnescapeDataString(url[(url.IndexOf("?t=", StringComparison.Ordinal) + 3)..]));

    [Fact]
    public void ConfirmAddress_SendsOnlyTheTellerALinkForTheirAddress()
    {
        services.Emails.ConfirmAddress(Pending, AuthorId);

        var email = services.Drain().ShouldHaveSingleItem();
        (email.Kind, email.To).ShouldBe((EmailKind.ConfirmEmail, Contributions.Email));
        var url = new Uri(email.Values[EmailTemplates.ConfirmUrl]);
        url.GetLeftPart(UriPartial.Path).ShouldBe($"{TestServices.Site}confirm");
        services.Confirmations.Read(Uri.UnescapeDataString(url.Query["?t=".Length..]))
            .ShouldBe(new AddressToConfirm(AuthorId, Contributions.Email));
        email.Values[EmailTemplates.LinkDays].ShouldBe("7");
    }

    [Fact]
    public void ConfirmAddress_SendsNothingWhenEmailIsOff()
    {
        services.Notifications.SiteUrl = null;

        services.Emails.ConfirmAddress(Pending, AuthorId);

        services.Drain().ShouldBeEmpty();
    }

    [Fact]
    public void Released_TellsOnlyTheCrew()
    {
        services.Emails.Released(Pending);

        services.Drain().ShouldHaveSingleItem().Kind.ShouldBe(EmailKind.NewJoke);
    }
}
