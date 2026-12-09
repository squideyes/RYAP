using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RYAP.Core;
using RYAP.Web;

namespace RYAP.UnitTests.Web;

public sealed class ServerJokeServiceTests
{
    private readonly IJokeRepository repository = Substitute.For<IJokeRepository>();
    private readonly ServerJokeService service;

    public ServerJokeServiceTests()
    {
        service = new ServerJokeService(
            repository, new ContributionValidator(), TestClock.Default, NullLogger<ServerJokeService>.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetShuffledJokesAsync_ReturnsEveryApprovedJoke()
    {
        var jokes = Enumerable.Range(1, 20)
            .Select(i => new Joke(i, $"Q{i}", $"A{i}", "Author", "Somewhere, PA, US", new DateOnly(2004, 2, 7)))
            .ToList();
        repository.GetApprovedAsync(Arg.Any<CancellationToken>()).Returns(jokes);

        var shuffled = await service.GetShuffledJokesAsync(Token);

        shuffled.OrderBy(j => j.Id).ShouldBe(jokes);
    }

    [Fact]
    public async Task ContributeAsync_DoesNotStoreAnInvalidContribution()
    {
        var contribution = Contributions.Valid();
        contribution.Website = "http://spam.example";

        var result = await service.ContributeAsync(contribution, Token);

        result.ShouldBe(ContributionResult.Invalid);
        await repository.DidNotReceiveWithAnyArgs().SubmitAsync(default!, default, Token);
    }

    [Theory]
    [InlineData(SubmissionOutcome.Saved, ContributionResult.Accepted)]
    [InlineData(SubmissionOutcome.DuplicateQuestion, ContributionResult.DuplicateQuestion)]
    [InlineData(SubmissionOutcome.AuthorBlocked, ContributionResult.Accepted)]
    public async Task ContributeAsync_MapsTheStoreOutcome(SubmissionOutcome outcome, ContributionResult expected)
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(outcome);

        var result = await service.ContributeAsync(Contributions.Valid(), Token);

        result.ShouldBe(expected);
        await repository.Received(1).SubmitAsync(
            Arg.Any<Contribution>(), TestClock.DefaultNow.UtcDateTime, Arg.Any<CancellationToken>());
    }
}
