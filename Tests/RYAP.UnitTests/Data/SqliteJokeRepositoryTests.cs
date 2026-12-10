using RYAP.Core;
using RYAP.Data;

namespace RYAP.UnitTests.Data;

public sealed class SqliteJokeRepositoryTests : IAsyncLifetime
{
    private static readonly DateTime Now = TestClock.DefaultNow.UtcDateTime;

    private TestDatabase database = null!;
    private SqliteJokeRepository repository = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        database = await TestDatabase.CreateAsync(Token);
        repository = new SqliteJokeRepository(database.Connections);
    }

    public ValueTask DisposeAsync() => database.DisposeAsync();

    [Fact]
    public async Task GetApprovedAsync_ReturnsTheSeededJokesWithAuthors()
    {
        var jokes = await repository.GetApprovedAsync(Token);

        jokes.Count.ShouldBe(Contributions.SeededJokeCount);
        jokes.ShouldAllBe(j => j.AuthorName.Length > 0 && j.AuthorLocation.Length > 0);
        jokes.ShouldContain(j => j.Answer == "In the R–chipaligo." && j.AddedOn == new DateOnly(2004, 2, 7));
    }

    [Fact]
    public async Task SubmitAsync_SavesTheJokeHiddenUntilApproved()
    {
        var receipt = await repository.SubmitAsync(Contributions.Valid(), Now, Token);

        receipt.Outcome.ShouldBe(SubmissionOutcome.Saved);
        (await repository.GetApprovedAsync(Token)).Count.ShouldBe(Contributions.SeededJokeCount);
        var pending = (await repository.GetSubmittedAsync(Token)).ShouldHaveSingleItem();
        pending.Question.ShouldBe(Contributions.Question);
        pending.AuthorEmail.ShouldBe(Contributions.Email);
        pending.SubmittedOnUtc.ShouldBe(Now);
        pending.SubmittedOnUtc.Kind.ShouldBe(DateTimeKind.Utc);
        receipt.JokeId.ShouldBe(pending.Id);
    }

    [Fact]
    public async Task SubmitAsync_RejectsASetupWeAlreadyHaveIgnoringCase()
    {
        var receipt = await repository.SubmitAsync(
            Contributions.Valid(Contributions.SeededQuestionDifferentCase), Now, Token);

        receipt.ShouldBe(new SubmissionReceipt(SubmissionOutcome.DuplicateQuestion));
        (await repository.GetSubmittedAsync(Token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task SubmitAsync_ReusesTheAuthorForTheSameEmail()
    {
        await repository.SubmitAsync(Contributions.Valid(), Now, Token);

        await repository.SubmitAsync(
            Contributions.Valid("Why couldn't the pirate play cards?", Contributions.Email.ToUpperInvariant()), Now, Token);

        var pending = await repository.GetSubmittedAsync(Token);
        pending.Count.ShouldBe(2);
        pending.Select(p => p.AuthorEmail).Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task SubmitAsync_IgnoresABlacklistedAuthor()
    {
        await repository.SubmitAsync(Contributions.Valid(), Now, Token);
        await BlacklistAsync(Contributions.Email);

        var receipt = await repository.SubmitAsync(
            Contributions.Valid("Why couldn't the pirate play cards?"), Now, Token);

        receipt.ShouldBe(new SubmissionReceipt(SubmissionOutcome.AuthorBlocked));
        (await repository.GetSubmittedAsync(Token)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task SetStatusAsync_ApprovingPublishesTheJoke()
    {
        await repository.SubmitAsync(Contributions.Valid(), Now, Token);
        var id = (await repository.GetSubmittedAsync(Token)).Single().Id;

        var changed = await repository.SetStatusAsync(id, JokeStatus.Approved, Now, Token);

        changed.ShouldBeTrue();
        (await repository.GetSubmittedAsync(Token)).ShouldBeEmpty();
        (await repository.GetApprovedAsync(Token)).ShouldContain(j => j.Id == id && j.AuthorName == Contributions.Name);
    }

    [Fact]
    public async Task SetStatusAsync_ReturnsFalseForAnUnknownJoke()
    {
        var changed = await repository.SetStatusAsync(9999, JokeStatus.Approved, Now, Token);

        changed.ShouldBeFalse();
    }

    [Fact]
    public async Task GetApprovedAsync_IncludesTheJokesAddedInDecember2026()
    {
        var jokes = await repository.GetApprovedAsync(Token);

        jokes.Count(j => j.AuthorName == "Anonymous" && j.AuthorLocation == "The Seven Seas")
            .ShouldBe(Contributions.AnonymousJokeCount);
        jokes.ShouldContain(j => j.Answer == "R–by’s." && j.AddedOn == new DateOnly(2026, 12, 9));
    }

    [Fact]
    public async Task GetApprovedAsync_StartsWithNoRatings()
    {
        var jokes = await repository.GetApprovedAsync(Token);

        jokes.ShouldAllBe(j => j.Rating == JokeRating.None);
    }

    [Fact]
    public async Task RateAsync_AveragesEveryVotersRating()
    {
        var jokeId = await FirstApprovedIdAsync();

        await repository.RateAsync(jokeId, Voters.First, 4, Now, Token);
        var rating = await repository.RateAsync(jokeId, Voters.Second, 1, Now, Token);

        rating.ShouldBe(new JokeRating(2, 2.5));
        (await repository.GetApprovedAsync(Token)).Single(j => j.Id == jokeId).Rating.ShouldBe(rating);
    }

    [Fact]
    public async Task RateAsync_ReplacesTheSameVotersEarlierRating()
    {
        var jokeId = await FirstApprovedIdAsync();

        await repository.RateAsync(jokeId, Voters.First, 5, Now, Token);
        var rating = await repository.RateAsync(jokeId, Voters.First, 0, Now, Token);

        rating.ShouldBe(new JokeRating(1, 0));
    }

    [Fact]
    public async Task RateAsync_ReturnsNullForAJokeThatIsNotShowing()
    {
        var pendingId = (await repository.SubmitAsync(Contributions.Valid(), Now, Token)).JokeId!.Value;

        (await repository.RateAsync(pendingId, Voters.First, 3, Now, Token)).ShouldBeNull();
        (await repository.RateAsync(9999, Voters.First, 3, Now, Token)).ShouldBeNull();
        (await repository.GetRatingsByVoterAsync(Voters.First, Token)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public async Task RateAsync_RefusesStarsOutOfRange(int stars)
    {
        var jokeId = await FirstApprovedIdAsync();

        await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => repository.RateAsync(jokeId, Voters.First, stars, Now, Token));
    }

    [Fact]
    public async Task GetRatingsByVoterAsync_ReturnsOnlyThatVotersRatings()
    {
        var ids = (await repository.GetApprovedAsync(Token)).Take(2).Select(j => j.Id).ToArray();
        await repository.RateAsync(ids[0], Voters.First, 5, Now, Token);
        await repository.RateAsync(ids[1], Voters.First, 2, Now, Token);
        await repository.RateAsync(ids[1], Voters.Second, 4, Now, Token);

        var mine = await repository.GetRatingsByVoterAsync(Voters.First, Token);

        mine.ShouldBe(new Dictionary<int, int> { [ids[0]] = 5, [ids[1]] = 2 }, ignoreOrder: true);
    }

    [Fact]
    public async Task FindAsync_ReturnsAJokeWhateverItsStatus()
    {
        var pendingId = (await repository.SubmitAsync(Contributions.Valid(), Now, Token)).JokeId!.Value;

        var joke = await repository.FindAsync(pendingId, Token);

        joke.ShouldBe(new ModeratedJoke(
            pendingId, Contributions.Question, Contributions.Answer, Contributions.Name,
            Contributions.Location, JokeStatus.Submitted));
        (await repository.FindAsync(9999, Token)).ShouldBeNull();
    }

    private async Task<int> FirstApprovedIdAsync() => (await repository.GetApprovedAsync(Token))[0].Id;

    private async Task BlacklistAsync(string email)
    {
        await using var connection = await database.Connections.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Authors SET Status = $status WHERE Email = $email";
        command.Parameters.AddWithValue("$status", (int)AuthorStatus.Blacklisted);
        command.Parameters.AddWithValue("$email", email);

        (await command.ExecuteNonQueryAsync(Token)).ShouldBe(1);
    }
}
