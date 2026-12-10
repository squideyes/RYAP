using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class JokeFilterTests
{
    private const string Question = "How does a pirate go on vacation?";
    private const string Answer = "In an R–V!";
    private const string AuthorName = "Barbara Chiment";
    private const string AuthorLocation = "Ramona, CA, US";

    private static readonly Joke joke = new(1, Question, Answer, AuthorName, AuthorLocation,
        new DateOnly(2016, 5, 1), JokeRating.None);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Matches_EveryJokeWhenTheFilterIsBlank(string? filter)
    {
        var matches = JokeFilter.Matches(joke, filter);

        matches.ShouldBeTrue();
    }

    [Theory]
    [InlineData("VACATION")]
    [InlineData("barbara")]
    [InlineData("ramona")]
    [InlineData("chiment pirate")]
    public void Matches_WordsFromAnyFieldIgnoringCase(string filter)
    {
        var matches = JokeFilter.Matches(joke, filter);

        matches.ShouldBeTrue();
    }

    [Fact]
    public void Matches_AHyphenAgainstTheDashInAJoke()
    {
        var matches = JokeFilter.Matches(joke, "r-v");

        matches.ShouldBeTrue();
    }

    [Fact]
    public void Matches_NothingUnlessEveryWordIsFound()
    {
        var matches = JokeFilter.Matches(joke, "pirate parrot");

        matches.ShouldBeFalse();
    }
}
