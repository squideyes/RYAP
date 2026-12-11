using Microsoft.AspNetCore.DataProtection;
using RYAP.Web.Tellers;

namespace RYAP.UnitTests.Web;

public sealed class ConfirmationLinksTests
{
    private static readonly AddressToConfirm Bluebeard = new(12, Contributions.Email);

    private readonly EphemeralDataProtectionProvider keys = new();

    [Fact]
    public void Read_ReturnsTheAddressTheTokenWasMadeFor()
    {
        var links = new ConfirmationLinks(keys, TimeProvider.System);

        links.Read(links.CreateToken(Bluebeard)).ShouldBe(Bluebeard);
    }

    [Fact]
    public void CreateUrl_PointsAtTheConfirmPage()
    {
        var links = new ConfirmationLinks(keys, TimeProvider.System);

        var url = links.CreateUrl(new Uri("https://ryouapirate.com/"), Bluebeard);

        url.GetLeftPart(UriPartial.Path).ShouldBe("https://ryouapirate.com/confirm");
        url.Query.ShouldStartWith($"?{ConfirmationLinks.TokenParameter}=");
    }

    [Fact]
    public void Read_RefusesAnExpiredToken()
    {
        var past = new TestClock(DateTimeOffset.UtcNow - ConfirmationLinks.Lifetime - TimeSpan.FromDays(1));
        var token = new ConfirmationLinks(keys, past).CreateToken(Bluebeard);

        new ConfirmationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    public void Read_RefusesAMangledToken(string? token) =>
        new ConfirmationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();

    [Fact]
    public void Read_RefusesAModerationTokenForTheSameKeys()
    {
        var token = new RYAP.Web.Notifications.ModerationLinks(keys, TimeProvider.System)
            .CreateToken(new(12, RYAP.Web.Notifications.ModerationAction.Approve));

        new ConfirmationLinks(keys, TimeProvider.System).Read(token).ShouldBeNull();
    }
}
