using RYAP.Web.Crew;

namespace RYAP.UnitTests.Web.Crew;

public sealed class ReturnUrlsTests
{
    [Theory]
    [InlineData("/crew/jokes/76")]
    [InlineData("/crew/emails?x=1")]
    public void Safe_KeepsAPathOnThisSite(string url)
    {
        ReturnUrls.Safe(url).ShouldBe(url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("crew")]
    public void Safe_SendsAnythingElseToTheCrewPage(string? url)
    {
        ReturnUrls.Safe(url).ShouldBe(ReturnUrls.Default);
    }
}
