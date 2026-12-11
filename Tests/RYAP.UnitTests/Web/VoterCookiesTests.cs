using Microsoft.AspNetCore.Http;
using RYAP.Web.Ratings;

namespace RYAP.UnitTests.Web;

public sealed class VoterCookiesTests
{
    private readonly TestServices services = new();

    [Fact]
    public void EnsureIssued_GivesANewBrowserASignedHttpOnlyCookie()
    {
        var context = new DefaultHttpContext();

        services.Voters.EnsureIssued(context);

        var setCookie = context.Response.Headers.SetCookie.ToString();
        setCookie.ShouldStartWith($"{VoterCookies.Name}=");
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldNotContain(Voters.First);
    }

    [Fact]
    public void EnsureIssued_KeepsAGoodCookie()
    {
        var context = services.WithVoterCookie();

        services.Voters.EnsureIssued(context);

        context.Response.Headers.SetCookie.ShouldBeEmpty();
    }

    [Fact]
    public void Read_ReturnsTheVoterIdTheCookieWasIssuedWith()
    {
        var voterId = services.Voters.Read(services.WithVoterCookie());

        voterId.ShouldNotBeNull().Length.ShouldBe(32);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-voter")]
    [InlineData(Voters.First)]
    public void Read_IgnoresAnUnsignedCookie(string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{VoterCookies.Name}={value}";

        services.Voters.Read(context).ShouldBeNull();
    }

    [Fact]
    public void Read_IgnoresACookieSignedWithAnotherKey()
    {
        var elsewhere = new TestServices().WithVoterCookie();

        services.Voters.Read(elsewhere).ShouldBeNull();
    }
}
