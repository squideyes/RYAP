using Microsoft.AspNetCore.DataProtection;
using RYAP.Web.Notifications;

namespace RYAP.UnitTests.Web;

public sealed class ModerationLinksTests
{
    private static readonly ModerationRequest Approve76 = new(76, ModerationAction.Approve);

    private readonly EphemeralDataProtectionProvider keys = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Read_ReturnsWhatTheTokenWasMadeFor(bool approve)
    {
        var links = new ModerationLinks(keys, TimeProvider.System);
        var request = new ModerationRequest(76, approve ? ModerationAction.Approve : ModerationAction.Reject);

        links.Read(links.CreateToken(request)).ShouldBe(request);
    }

    [Fact]
    public void CreateUrl_PointsAtTheConfirmPage()
    {
        var links = new ModerationLinks(keys, TimeProvider.System);

        var url = links.CreateUrl(new Uri("https://ryouapirate.com/"), Approve76);

        url.GetLeftPart(UriPartial.Path).ShouldBe("https://ryouapirate.com/moderate");
        url.Query.ShouldStartWith($"?{ModerationLinks.TokenParameter}=");
    }

    [Fact]
    public void Read_RefusesAnExpiredToken()
    {
        var past = new TestClock(DateTimeOffset.UtcNow - ModerationLinks.Lifetime - TimeSpan.FromDays(1));
        var token = new ModerationLinks(keys, past).CreateToken(Approve76);

        new ModerationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();
    }

    [Fact]
    public void Read_RefusesATokenFromOtherKeys()
    {
        var token = new ModerationLinks(new EphemeralDataProtectionProvider(), TimeProvider.System).CreateToken(Approve76);

        new ModerationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    public void Read_RefusesNonsense(string? token)
    {
        new ModerationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();
    }
}
