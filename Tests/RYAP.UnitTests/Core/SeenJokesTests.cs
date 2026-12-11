using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class SeenJokesTests
{
    [Fact]
    public void Encode_ThenDecode_GivesBackTheIds()
    {
        int[] ids = [1, 7, 8, 75, 128, SeenJokes.MaxJokeId];

        SeenJokes.Decode(SeenJokes.Encode(ids)).Order().ShouldBe(ids);
    }

    [Fact]
    public void Encode_IsShortAndCookieSafe()
    {
        var value = SeenJokes.Encode(Enumerable.Range(1, 200));

        value.Length.ShouldBeLessThan(40);
        value.ShouldAllBe(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_');
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(SeenJokes.MaxJokeId + 1)]
    public void Encode_LeavesOutIdsTheCookieCantHold(int id)
    {
        SeenJokes.Encode([id]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    public void Decode_GivesNothingForAMissingOrGarbledCookie(string? value)
    {
        SeenJokes.Decode(value).ShouldBeEmpty();
    }

    [Fact]
    public void Decode_RefusesAnOversizedCookie()
    {
        SeenJokes.Decode(new string('A', 4000)).ShouldBeEmpty();
    }

    [Fact]
    public void UnseenFirst_PutsTheSeenJokesAtTheBackKeepingEachGroupsOrder()
    {
        List<Joke> jokes = [Joke(5), Joke(3), Joke(9), Joke(1), Joke(7)];

        var dealt = SeenJokes.UnseenFirst(jokes, new HashSet<int> { 3, 1 });

        dealt.Select(j => j.Id).ShouldBe([5, 9, 7, 3, 1]);
    }

    [Fact]
    public void UnseenFirst_KeepsTheOrderOnceEveryJokeIsSeen()
    {
        List<Joke> jokes = [Joke(2), Joke(4), Joke(6)];

        SeenJokes.UnseenFirst(jokes, new HashSet<int> { 2, 4, 6 }).Select(j => j.Id).ShouldBe([2, 4, 6]);
    }

    private static Joke Joke(int id) =>
        new(id, $"Q{id}", $"A{id}", "Author", "Somewhere, PA, US", new DateOnly(2004, 2, 7), JokeRating.None);
}
