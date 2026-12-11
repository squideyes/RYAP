using Microsoft.AspNetCore.Identity;
using RYAP.Web.Admin;
using RYAP.Web.Crew;

namespace RYAP.UnitTests.Web.Crew;

public sealed class CrewCommandTests
{
    private const string Password = "shiver-me-timbers";

    [Fact]
    public async Task RunAsync_PrintsAHashThatVerifies()
    {
        using var output = new StringWriter();

        var exitCode = await CrewCommand.RunAsync(["crew", "hash"], new StringReader(Password + "\n"), output);

        exitCode.ShouldBe(0);
        var hash = output.ToString().Trim();
        hash.ShouldNotContain(Password);
        new PasswordHasher<CrewMember>().VerifyHashedPassword(new CrewMember(), hash, Password)
            .ShouldNotBe(PasswordVerificationResult.Failed);
    }

    [Fact]
    public async Task RunAsync_RefusesAnEmptyPassword()
    {
        using var output = new StringWriter();

        (await CrewCommand.RunAsync(["crew", "hash"], new StringReader(""), output)).ShouldBe(1);
    }

    [Fact]
    public async Task RunAsync_ExplainsItself()
    {
        using var output = new StringWriter();

        (await CrewCommand.RunAsync(["crew"], new StringReader(""), output)).ShouldBe(2);
        output.ToString().ShouldContain("crew hash");
    }
}
