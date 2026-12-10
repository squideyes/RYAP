using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using RYAP.Core;
using RYAP.Web.Tellers;

namespace RYAP.UnitTests.Web;

public sealed class TellerCookiesTests
{
    private static readonly Teller Bluebeard = new(Contributions.Email, Contributions.Name, Contributions.Location);

    private readonly TellerCookies cookies = new(new EphemeralDataProtectionProvider());

    [Fact]
    public void Read_ReturnsWhoWasRemembered()
    {
        var context = new DefaultHttpContext();

        cookies.Remember(context, Bluebeard);

        cookies.Read(NextRequest(context)).ShouldBe(Bluebeard);
    }

    [Fact]
    public void Remember_KeepsTheAddressOutOfSightAndAwayFromScripts()
    {
        var context = new DefaultHttpContext();

        cookies.Remember(context, Bluebeard);

        var header = context.Response.Headers.SetCookie.ToString();
        header.ShouldStartWith($"{TellerCookies.Name}=");
        header.ShouldContain("httponly", Case.Insensitive);
        header.ShouldNotContain("bluebeard", Case.Insensitive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("forged")]
    public void Read_IgnoresAMissingOrForgedCookie(string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{TellerCookies.Name}={value}";

        cookies.Read(context).ShouldBeNull();
    }

    [Fact]
    public void Forget_ExpiresTheCookie()
    {
        var context = new DefaultHttpContext();

        TellerCookies.Forget(context);

        var header = context.Response.Headers.SetCookie.ToString();
        header.ShouldStartWith($"{TellerCookies.Name}=;");
        header.ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
    }

    private static DefaultHttpContext NextRequest(DefaultHttpContext previous)
    {
        var next = new DefaultHttpContext();
        next.Request.Headers.Cookie = previous.Response.Headers.SetCookie.ToString().Split(';')[0];
        return next;
    }
}
