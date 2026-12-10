using Microsoft.AspNetCore.Http;
using RYAP.Web.Ratings;

namespace RYAP.UnitTests.Web;

public sealed class VoterCookieTests
{
    [Fact]
    public void ReadOrIssue_SetsAnHttpOnlyCookieTheFirstTime()
    {
        var context = new DefaultHttpContext();

        var voterId = VoterCookie.ReadOrIssue(context);

        voterId.Length.ShouldBe(32);
        var setCookie = context.Response.Headers.SetCookie.ToString();
        setCookie.ShouldStartWith($"{VoterCookie.Name}={voterId}");
        setCookie.ShouldContain("httponly", Case.Insensitive);
    }

    [Fact]
    public void ReadOrIssue_KeepsAnExistingVoter()
    {
        var context = WithCookie(Voters.First);

        var voterId = VoterCookie.ReadOrIssue(context);

        voterId.ShouldBe(Voters.First);
        context.Response.Headers.SetCookie.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-voter")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("0123456789abcdef0123456789abcdef00")]
    public void Read_IgnoresAMalformedCookie(string value)
    {
        VoterCookie.Read(WithCookie(value)).ShouldBeNull();
    }

    private static DefaultHttpContext WithCookie(string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{VoterCookie.Name}={value}";

        return context;
    }
}
