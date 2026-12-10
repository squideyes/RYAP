using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class JokeFilterTests
{
    private const string Question = "How does a pirate go on vacation?";
    private const string Answer = "In an R–V!";
    private const string AuthorName = "Barbara Chiment";
    private const string AuthorLocation = "Ramona, CA, US";
    private const int AddedYear = 2004;

    private static readonly Joke unrated = AJoke(JokeRating.None);
    private static readonly Joke ratedThreeAndAHalf = AJoke(new JokeRating(2, 3.5));

    [Fact]
    public void Matches_EveryJokeWhenEmpty()
    {
        var filter = new JokeFilter { Words = "   " };

        filter.IsEmpty.ShouldBeTrue();
        filter.Matches(unrated).ShouldBeTrue();
        filter.Matches(ratedThreeAndAHalf).ShouldBeTrue();
    }

    [Theory]
    [InlineData("VACATION")]
    [InlineData("barbara")]
    [InlineData("ramona")]
    [InlineData("chiment pirate")]
    public void Matches_WordsFromAnyFieldIgnoringCase(string words)
    {
        var filter = new JokeFilter { Words = words };

        filter.Matches(unrated).ShouldBeTrue();
    }

    [Fact]
    public void Matches_AHyphenAgainstTheDashInAJoke()
    {
        var filter = new JokeFilter { Words = "r-v" };

        filter.Matches(unrated).ShouldBeTrue();
    }

    [Fact]
    public void Matches_NothingUnlessEveryWordIsFound()
    {
        var filter = new JokeFilter { Words = "pirate parrot" };

        filter.Matches(unrated).ShouldBeFalse();
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Matches_RatedJokesAtOrAboveMinStars(int minStars, bool expected)
    {
        var filter = new JokeFilter { MinStars = minStars };

        filter.Matches(ratedThreeAndAHalf).ShouldBe(expected);
        filter.Matches(unrated).ShouldBeFalse();
    }

    [Fact]
    public void Matches_OnlyUnratedJokesWhenAsked()
    {
        var filter = new JokeFilter { Unrated = true };

        filter.Matches(unrated).ShouldBeTrue();
        filter.Matches(ratedThreeAndAHalf).ShouldBeFalse();
    }

    [Theory]
    [InlineData(AddedYear, true)]
    [InlineData(AddedYear + 1, false)]
    public void Matches_JokesAddedInTheYear(int year, bool expected)
    {
        var filter = new JokeFilter { Year = year };

        filter.Matches(unrated).ShouldBe(expected);
    }

    private static Joke AJoke(JokeRating rating) =>
        new(1, Question, Answer, AuthorName, AuthorLocation, new DateOnly(AddedYear, 2, 7), rating);
}
