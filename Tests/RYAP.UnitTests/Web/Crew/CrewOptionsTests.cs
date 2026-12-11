using RYAP.Web.Crew;

namespace RYAP.UnitTests.Web.Crew;

public sealed class CrewOptionsTests
{
    private const string Marie = "marie@example.com";
    private const string Louis = "louis@example.com";

    [Fact]
    public void Addresses_AreTheMembersEmailAddresses()
    {
        var options = Roster(Marie, $" {Louis} ");

        options.Addresses().ShouldBe([Marie, Louis]);
    }

    [Fact]
    public void Addresses_SkipNamesThatAreNotEmailAddresses()
    {
        var options = Roster("crew", Marie, "", "Marie <marie@example.com>");

        options.Addresses().ShouldBe([Marie]);
    }

    [Fact]
    public void Addresses_ListAMemberOnce()
    {
        var options = Roster(Marie, Marie.ToUpperInvariant());

        options.Addresses().ShouldHaveSingleItem().ShouldBe(Marie);
    }

    private static CrewOptions Roster(params string[] userNames)
    {
        var options = new CrewOptions();

        foreach (var userName in userNames)
            options.Members.Add(new CrewMember { UserName = userName });

        return options;
    }
}
