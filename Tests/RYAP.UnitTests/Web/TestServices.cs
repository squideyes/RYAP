using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using RYAP.Web.Crew;
using RYAP.Web.Notifications;
using RYAP.Web.Ratings;
using RYAP.Web.Tellers;

namespace RYAP.UnitTests.Web;

/// <summary>The web layer's helpers, wired as the site wires them, with keys that live only for the test.</summary>
internal sealed class TestServices
{
    public const string Crew = "crew@ryap.test";
    public const string SecondMate = "mate@ryap.test";
    public const string Sender = "R-You A Pirate <ahoy@ryap.test>";
    public static readonly Uri Site = new("https://ryouapirate.test/");

    public IDataProtectionProvider DataProtection { get; } = new EphemeralDataProtectionProvider();

    public EmailQueue Queue { get; } = new();

    public NotificationOptions Notifications { get; } = new()
    {
        From = Sender,
        ResendApiKey = "re_test",
        SiteUrl = Site
    };

    public CrewOptions Roster { get; } = new() { Members = { new CrewMember { UserName = Crew } } };

    public ModerationLinks Links => new(DataProtection, TestClock.Default);

    public ConfirmationLinks Confirmations => new(DataProtection, TestClock.Default);

    public TellerCookies Tellers => new(DataProtection);

    public VoterCookies Voters => new(DataProtection);

    public NetworkFingerprint Networks { get; } = new(new byte[32]);

    public JokeEmails Emails => new(Queue, Links, Confirmations, Options.Create(Notifications), Options.Create(Roster), TestClock.Default);

    public ContactEmails Contact => new(Queue, Options.Create(Notifications), Options.Create(Roster));

    /// <summary>A request carrying a voter cookie as a page view would have issued it.</summary>
    public DefaultHttpContext WithVoterCookie()
    {
        var page = new DefaultHttpContext();
        Voters.EnsureIssued(page);

        var cookie = page.Response.Headers.SetCookie.ToString().Split(';')[0];
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = cookie;

        return context;
    }

    public List<OutgoingEmail> Drain()
    {
        var emails = new List<OutgoingEmail>();

        while (Queue.TryDequeue(out var email))
            emails.Add(email);

        return emails;
    }
}
