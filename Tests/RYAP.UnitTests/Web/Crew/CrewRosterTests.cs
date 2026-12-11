using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using RYAP.Web.Crew;

namespace RYAP.UnitTests.Web.Crew;

public sealed class CrewRosterTests
{
    private const string UserName = "marie@example.com";
    private const string Password = "shiver-me-timbers";

    private readonly CrewRoster roster;

    public CrewRosterTests()
    {
        var hasher = new PasswordHasher<CrewMember>();
        var options = new CrewOptions();
        options.Members.Add(new CrewMember
        {
            UserName = UserName,
            DisplayName = "Marie",
            PasswordHash = hasher.HashPassword(new CrewMember(), Password)
        });
        options.Members.Add(new CrewMember { UserName = "nohash" });

        roster = new CrewRoster(new FixedOptions(options), hasher);
    }

    private sealed class FixedOptions(CrewOptions value) : IOptionsMonitor<CrewOptions>
    {
        public CrewOptions CurrentValue => value;

        public CrewOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<CrewOptions, string?> listener) => null;
    }

    [Theory]
    [InlineData(UserName)]
    [InlineData("MARIE@EXAMPLE.COM")]
    [InlineData(" marie@example.com ")]
    public void Verify_LetsAMemberInWithTheirPassword(string userName)
    {
        roster.Verify(userName, Password).ShouldNotBeNull().Greeting.ShouldBe("Marie");
    }

    [Theory]
    [InlineData(UserName, "wrong")]
    [InlineData(UserName, "SHIVER-ME-TIMBERS")]
    [InlineData("stowaway", Password)]
    [InlineData("nohash", "")]
    [InlineData("", Password)]
    [InlineData(null, null)]
    public void Verify_TurnsAwayEveryoneElse(string? userName, string? password)
    {
        roster.Verify(userName, password).ShouldBeNull();
    }
}
