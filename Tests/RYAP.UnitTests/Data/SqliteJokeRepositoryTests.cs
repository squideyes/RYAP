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
        var outcome = await repository.SubmitAsync(Contributions.Valid(), Now, Token);

        outcome.ShouldBe(SubmissionOutcome.Saved);
        (await repository.GetApprovedAsync(Token)).Count.ShouldBe(Contributions.SeededJokeCount);
        var pending = (await repository.GetSubmittedAsync(Token)).ShouldHaveSingleItem();
        pending.Question.ShouldBe(Contributions.Question);
        pending.AuthorEmail.ShouldBe(Contributions.Email);
        pending.SubmittedOnUtc.ShouldBe(Now);
        pending.SubmittedOnUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public async Task SubmitAsync_RejectsASetupWeAlreadyHaveIgnoringCase()
    {
        var outcome = await repository.SubmitAsync(
            Contributions.Valid(Contributions.SeededQuestionDifferentCase), Now, Token);

        outcome.ShouldBe(SubmissionOutcome.DuplicateQuestion);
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

        var outcome = await repository.SubmitAsync(
            Contributions.Valid("Why couldn't the pirate play cards?"), Now, Token);

        outcome.ShouldBe(SubmissionOutcome.AuthorBlocked);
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
