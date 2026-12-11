using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class PlacesTests
{
    [Theory]
    [InlineData("Drexel Hill, PA, US", "Drexel Hill, PA")]
    [InlineData("Toronto, ON, CA", "Toronto, ON")]
    public void WithoutCountry_DropsAClosingCountryCode(string location, string expected)
    {
        var place = Places.WithoutCountry(location);

        place.ShouldBe(expected);
    }

    [Theory]
    [InlineData("The Seven Seas")]
    [InlineData("Port Royal, Jamaica")]
    [InlineData("Yonkers, NY")]
    [InlineData("Lima, Peru, South America")]
    public void WithoutCountry_LeavesOtherPlacesAlone(string location)
    {
        var place = Places.WithoutCountry(location);

        place.ShouldBe(location);
    }
}
