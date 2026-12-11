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
        var receipt = await SubmitConfirmedAsync(Contributions.Valid());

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
        await SubmitConfirmedAsync(Contributions.Valid());

        await repository.SubmitAsync(
            Contributions.Valid("Why couldn't the pirate play cards?", Contributions.Email.ToUpperInvariant()), Now, Token);

        var pending = await repository.GetSubmittedAsync(Token);
        pending.Count.ShouldBe(2);
        pending.Select(p => p.AuthorEmail).Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task SubmitAsync_IgnoresABlacklistedAuthor()
    {
        await SubmitConfirmedAsync(Contributions.Valid());
        await BlacklistAsync(Contributions.Email);

        var receipt = await repository.SubmitAsync(
            Contributions.Valid("Why couldn't the pirate play cards?"), Now, Token);

        receipt.ShouldBe(new SubmissionReceipt(SubmissionOutcome.AuthorBlocked));
        (await repository.GetSubmittedAsync(Token)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task SetStatusAsync_ApprovingPublishesTheJoke()
    {
        await SubmitConfirmedAsync(Contributions.Valid());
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

        await repository.RateAsync(jokeId, Voters.First, null, 4, Now, Token);
        var rating = await repository.RateAsync(jokeId, Voters.Second, null, 1, Now, Token);

        rating.ShouldBe(new JokeRating(2, 2.5));
        (await repository.GetApprovedAsync(Token)).Single(j => j.Id == jokeId).Rating.ShouldBe(rating);
    }

    [Fact]
    public async Task RateAsync_ReplacesTheSameVotersEarlierRating()
    {
        var jokeId = await FirstApprovedIdAsync();

        await repository.RateAsync(jokeId, Voters.First, null, 5, Now, Token);
        var rating = await repository.RateAsync(jokeId, Voters.First, null, 0, Now, Token);

        rating.ShouldBe(new JokeRating(1, 0));
    }

    [Fact]
    public async Task RateAsync_ReturnsNullForAJokeThatIsNotShowing()
    {
        var pendingId = (await SubmitConfirmedAsync(Contributions.Valid())).JokeId!.Value;

        (await repository.RateAsync(pendingId, Voters.First, null, 3, Now, Token)).ShouldBeNull();
        (await repository.RateAsync(9999, Voters.First, null, 3, Now, Token)).ShouldBeNull();
        (await repository.GetRatingsByVoterAsync(Voters.First, Token)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public async Task RateAsync_RefusesStarsOutOfRange(int stars)
    {
        var jokeId = await FirstApprovedIdAsync();

        await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => repository.RateAsync(jokeId, Voters.First, null, stars, Now, Token));
    }

    [Fact]
    public async Task GetRatingsByVoterAsync_ReturnsOnlyThatVotersRatings()
    {
        var ids = (await repository.GetApprovedAsync(Token)).Take(2).Select(j => j.Id).ToArray();
        await repository.RateAsync(ids[0], Voters.First, null, 5, Now, Token);
        await repository.RateAsync(ids[1], Voters.First, null, 2, Now, Token);
        await repository.RateAsync(ids[1], Voters.Second, null, 4, Now, Token);

        var mine = await repository.GetRatingsByVoterAsync(Voters.First, Token);

        mine.ShouldBe(new Dictionary<int, int> { [ids[0]] = 5, [ids[1]] = 2 }, ignoreOrder: true);
    }

    [Fact]
    public async Task FindAsync_ReturnsAJokeWhateverItsStatus()
    {
        var pendingId = (await SubmitConfirmedAsync(Contributions.Valid())).JokeId!.Value;

        var joke = await repository.FindAsync(pendingId, Token);

        joke.ShouldBe(new ModeratedJoke(
            pendingId, Contributions.Question, Contributions.Answer, Contributions.Name,
            Contributions.Location, Contributions.Email, DateOnly.FromDateTime(Now), JokeStatus.Submitted, JokeRating.None));
        (await repository.FindAsync(9999, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task RateAsync_CountsOnlySoManyVotersFromOneNetwork()
    {
        var jokeId = await FirstApprovedIdAsync();

        for (var voter = 1; voter <= RatingRules.MaxVotersPerNetwork + 2; voter++)
            await repository.RateAsync(jokeId, Voters.Numbered(voter), Voters.HomeNetwork, 5, Now.AddMinutes(voter), Token);

        var rating = await repository.RateAsync(jokeId, Voters.First, null, 0, Now, Token);

        rating.ShouldBe(new JokeRating(RatingRules.MaxVotersPerNetwork + 1, 5.0 * RatingRules.MaxVotersPerNetwork / (RatingRules.MaxVotersPerNetwork + 1)));
    }

    [Fact]
    public async Task RateAsync_LetsAVoterOnAFullNetworkChangeTheirRating()
    {
        var jokeId = await FirstApprovedIdAsync();
        for (var voter = 1; voter <= RatingRules.MaxVotersPerNetwork; voter++)
            await repository.RateAsync(jokeId, Voters.Numbered(voter), Voters.HomeNetwork, 5, Now.AddMinutes(voter), Token);

        var rating = await repository.RateAsync(jokeId, Voters.Numbered(1), Voters.HomeNetwork, 2, Now.AddHours(1), Token);

        rating.ShouldBe(new JokeRating(RatingRules.MaxVotersPerNetwork, (2.0 + 5 * (RatingRules.MaxVotersPerNetwork - 1)) / RatingRules.MaxVotersPerNetwork));
        (await repository.GetRatingsByVoterAsync(Voters.Numbered(1), Token)).ShouldContainKeyAndValue(jokeId, 2);
    }

    [Fact]
    public async Task GetForModerationAsync_ListsEveryJokeNewestFirst()
    {
        var pendingId = (await SubmitConfirmedAsync(Contributions.Valid())).JokeId!.Value;

        var jokes = await repository.GetForModerationAsync(Token);

        jokes.Count.ShouldBe(Contributions.SeededJokeCount + 1);
        jokes[0].Id.ShouldBe(pendingId);
        jokes[0].Status.ShouldBe(JokeStatus.Submitted);
        jokes.Select(j => j.Id).ShouldBeInOrder(SortDirection.Descending);
    }

    [Fact]
    public async Task GetForModerationAsync_CarriesEachJokesRating()
    {
        var jokeId = await FirstApprovedIdAsync();
        await repository.RateAsync(jokeId, Voters.First, null, 4, Now, Token);
        await repository.RateAsync(jokeId, Voters.Second, null, 1, Now, Token);

        var jokes = await repository.GetForModerationAsync(Token);

        jokes.Single(j => j.Id == jokeId).Rating.ShouldBe(new JokeRating(2, 2.5));
        jokes.Where(j => j.Id != jokeId).ShouldAllBe(j => j.Rating == JokeRating.None);
    }

    [Fact]
    public async Task UpdateAsync_ChangesTheJokeAndItsTeller()
    {
        var pendingId = (await SubmitConfirmedAsync(Contributions.Valid())).JokeId!.Value;
        var edit = new JokeEdit(pendingId, " What be a pirate's favourite letter? ", "Ye'd think R.", "Cap'n Ed", "Media, PA");

        var outcome = await repository.UpdateAsync(edit, Now, Token);

        outcome.ShouldBe(EditOutcome.Saved);
        var joke = (await repository.FindAsync(pendingId, Token)).ShouldNotBeNull();
        joke.Question.ShouldBe("What be a pirate's favourite letter?");
        joke.Answer.ShouldBe(edit.Answer);
        joke.AuthorName.ShouldBe(edit.AuthorName);
        joke.AuthorLocation.ShouldBe(edit.AuthorLocation);
    }

    [Fact]
    public async Task UpdateAsync_RefusesAnotherJokesQuestion()
    {
        var pendingId = (await SubmitConfirmedAsync(Contributions.Valid())).JokeId!.Value;
        var taken = (await repository.GetApprovedAsync(Token))[0];

        var outcome = await repository.UpdateAsync(
            new JokeEdit(pendingId, taken.Question, "Another answer", Contributions.Name, Contributions.Location), Now, Token);

        outcome.ShouldBe(EditOutcome.DuplicateQuestion);
        (await repository.FindAsync(pendingId, Token))!.Question.ShouldBe(Contributions.Question);
    }

    [Fact]
    public async Task UpdateAsync_ReportsAMissingJoke()
    {
        var outcome = await repository.UpdateAsync(
            new JokeEdit(9999, Contributions.Question, Contributions.Answer, Contributions.Name, Contributions.Location), Now, Token);

        outcome.ShouldBe(EditOutcome.NotFound);
    }


    [Fact]
    public async Task SubmitAsync_HoldsANewTellersJokeOutOfTheCrewsSight()
    {
        var receipt = await repository.SubmitAsync(Contributions.Valid(), Now, Token);

        receipt.EmailConfirmed.ShouldBeFalse();
        receipt.AuthorId.ShouldNotBeNull();
        (await repository.GetSubmittedAsync(Token)).ShouldBeEmpty();
        (await repository.GetForModerationAsync(Token)).ShouldNotContain(j => j.Id == receipt.JokeId);
        (await repository.FindAsync(receipt.JokeId!.Value, Token)).ShouldBeNull();
    }

    [Fact]
    public async Task ConfirmEmailAsync_ReleasesEveryJokeThatWaitedOnTheAddress()
    {
        var first = await repository.SubmitAsync(Contributions.Valid(), Now, Token);
        await repository.SubmitAsync(Contributions.Valid("Why couldn't the pirate play cards?"), Now, Token);

        var confirmation = await repository.ConfirmEmailAsync(
            first.AuthorId!.Value, Contributions.Email.ToUpperInvariant(), Now, Token);

        confirmation.ShouldNotBeNull();
        confirmation.NewlyConfirmed.ShouldBeTrue();
        confirmation.AuthorName.ShouldBe(Contributions.Name);
        confirmation.Held.Select(j => j.Id).ShouldBe(
            (await repository.GetSubmittedAsync(Token)).Select(j => j.Id));
        confirmation.Held.Count.ShouldBe(2);
    }

    [Fact]
    public async Task ConfirmEmailAsync_LetsLaterJokesStraightThrough()
    {
        await SubmitConfirmedAsync(Contributions.Valid());

        var later = await repository.SubmitAsync(Contributions.Valid("Why couldn't the pirate play cards?"), Now, Token);

        later.EmailConfirmed.ShouldBeTrue();
        var again = (await repository.ConfirmEmailAsync(later.AuthorId!.Value, Contributions.Email, Now, Token)).ShouldNotBeNull();
        again.NewlyConfirmed.ShouldBeFalse();
        again.Held.ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfirmEmailAsync_RefusesAnAddressThatIsNotTheTellers()
    {
        var receipt = await repository.SubmitAsync(Contributions.Valid(), Now, Token);

        (await repository.ConfirmEmailAsync(receipt.AuthorId!.Value, "someone@example.com", Now, Token)).ShouldBeNull();
        (await repository.GetSubmittedAsync(Token)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfirmEmailAsync_RefusesABlacklistedTeller()
    {
        var receipt = await repository.SubmitAsync(Contributions.Valid(), Now, Token);
        await BlacklistAsync(Contributions.Email);

        (await repository.ConfirmEmailAsync(receipt.AuthorId!.Value, Contributions.Email, Now, Token)).ShouldBeNull();
    }

    private async Task<SubmissionReceipt> SubmitConfirmedAsync(Contribution contribution)
    {
        var receipt = await repository.SubmitAsync(contribution, Now, Token);

        if (receipt.AuthorId is { } authorId)
            await repository.ConfirmEmailAsync(authorId, contribution.Email, Now, Token);

        return receipt;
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
