using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RYAP.Core;
using RYAP.Web;
using RYAP.Web.Notifications;
using RYAP.Web.Ratings;

namespace RYAP.UnitTests.Web;

public sealed class ServerJokeServiceTests
{
    private const int NewJokeId = 76;

    private readonly IJokeRepository repository = Substitute.For<IJokeRepository>();
    private readonly IHttpContextAccessor http = Substitute.For<IHttpContextAccessor>();
    private readonly NewJokeQueue newJokes = new();
    private readonly ServerJokeService service;

    public ServerJokeServiceTests()
    {
        service = new ServerJokeService(
            repository, new ContributionValidator(), http, newJokes, TestClock.Default,
            NullLogger<ServerJokeService>.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetShuffledJokesAsync_ReturnsEveryApprovedJoke()
    {
        var jokes = Enumerable.Range(1, 20)
            .Select(i => new Joke(i, $"Q{i}", $"A{i}", "Author", "Somewhere, PA, US", new DateOnly(2004, 2, 7), JokeRating.None))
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
            .Returns(new SubmissionReceipt(outcome, outcome == SubmissionOutcome.Saved ? NewJokeId : null));

        var result = await service.ContributeAsync(Contributions.Valid(), Token);

        result.ShouldBe(expected);
        await repository.Received(1).SubmitAsync(
            Arg.Any<Contribution>(), TestClock.DefaultNow.UtcDateTime, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ContributeAsync_QueuesASavedJokeForTheModeratorEmail()
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId));

        await service.ContributeAsync(Contributions.Valid(), Token);

        var queued = await FirstQueuedAsync();
        queued.ShouldBe(new PendingJoke(
            NewJokeId, Contributions.Question, Contributions.Answer, Contributions.Name,
            Contributions.Location, Contributions.Email, TestClock.DefaultNow.UtcDateTime));
    }

    [Fact]
    public async Task GetMyRatingsAsync_IsEmptyForABrowserThatHasNotRated()
    {
        http.HttpContext.Returns(new DefaultHttpContext());

        var mine = await service.GetMyRatingsAsync(Token);

        mine.ShouldBeEmpty();
        await repository.DidNotReceiveWithAnyArgs().GetRatingsByVoterAsync(default!, Token);
    }

    [Fact]
    public async Task GetMyRatingsAsync_LooksUpTheVoterInTheCookie()
    {
        http.HttpContext.Returns(WithVoter(Voters.First));
        repository.GetRatingsByVoterAsync(Voters.First, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, int> { [3] = 5 });

        var mine = await service.GetMyRatingsAsync(Token);

        mine.ShouldContainKeyAndValue(3, 5);
    }

    [Fact]
    public async Task RateAsync_GivesANewBrowserAVoterId()
    {
        var context = new DefaultHttpContext();
        http.HttpContext.Returns(context);
        repository.RateAsync(3, Arg.Any<string>(), 4, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new JokeRating(1, 4));

        var rating = await service.RateAsync(3, 4, Token);

        rating.ShouldBe(new JokeRating(1, 4));
        context.Response.Headers.SetCookie.ToString().ShouldStartWith($"{VoterCookie.Name}=");
    }

    [Fact]
    public async Task RateAsync_RatesAsTheVoterInTheCookie()
    {
        http.HttpContext.Returns(WithVoter(Voters.First));

        await service.RateAsync(3, 2, Token);

        await repository.Received(1).RateAsync(
            3, Voters.First, 2, TestClock.DefaultNow.UtcDateTime, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(RatingRules.MinStars - 1)]
    [InlineData(RatingRules.MaxStars + 1)]
    public async Task RateAsync_IgnoresStarsOutOfRange(int stars)
    {
        http.HttpContext.Returns(WithVoter(Voters.First));

        var rating = await service.RateAsync(3, stars, Token);

        rating.ShouldBeNull();
        await repository.DidNotReceiveWithAnyArgs().RateAsync(default, default!, default, default, Token);
    }

    private async Task<PendingJoke> FirstQueuedAsync()
    {
        await foreach (var joke in newJokes.ReadAllAsync(Token))
            return joke;

        throw new InvalidOperationException("Nothing was queued.");
    }

    private static DefaultHttpContext WithVoter(string voterId)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{VoterCookie.Name}={voterId}";

        return context;
    }
}
