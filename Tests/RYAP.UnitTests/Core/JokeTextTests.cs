using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class JokeTextTests
{
    [Theory]
    [InlineData("  Anne   Bonny \t", "Anne Bonny")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Clean_TrimsAndSqueezesWhitespace(string? text, string expected) =>
        JokeText.Clean(text).ShouldBe(expected);

    [Theory]
    [InlineData("Why did the pirate blush", "Why did the pirate blush?")]
    [InlineData("  Why did the pirate blush?  ", "Why did the pirate blush?")]
    [InlineData("Why did the pirate blush.", "Why did the pirate blush?")]
    [InlineData("Why did the pirate blush ,", "Why did the pirate blush?")]
    [InlineData("Why did the pirate…", "Why did the pirate…?")]
    [InlineData("Why did the pirate...", "Why did the pirate...?")]
    [InlineData("   ", "")]
    public void Setup_EndsWithAQuestionMark(string text, string expected) =>
        JokeText.Setup(text).ShouldBe(expected);

    [Theory]
    [InlineData("He saw the ship's bottom", "He saw the ship's bottom!")]
    [InlineData(" He saw the ship's bottom! ", "He saw the ship's bottom!")]
    [InlineData("He saw the ship's bottom.", "He saw the ship's bottom!")]
    [InlineData("Who knows?", "Who knows?!")]
    [InlineData("", "")]
    public void Zinger_EndsWithAnExclamationMark(string text, string expected) =>
        JokeText.Zinger(text).ShouldBe(expected);

    [Theory]
    [InlineData(" new york ,NY ", "new york, NY")]
    [InlineData("Drexel Hill,PA,  US", "Drexel Hill, PA, US")]
    [InlineData("The Seven Seas", "The Seven Seas")]
    public void Location_JoinsItsPartsWithACommaAndASpace(string text, string expected) =>
        JokeText.Location(text).ShouldBe(expected);
}
