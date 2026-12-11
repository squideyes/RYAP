using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using RYAP.Core;
using RYAP.Core.Email;
using RYAP.Web;
using RYAP.Web.Seen;

namespace RYAP.UnitTests.Web;

public sealed class ServerJokeServiceTests
{
    private const int NewJokeId = 76;
    private const int JokeId = 3;
    private const int AuthorId = 12;

    private static readonly IPAddress HomeAddress = IPAddress.Parse("203.0.113.7");

    private readonly IJokeRepository repository = Substitute.For<IJokeRepository>();
    private readonly IHttpContextAccessor http = Substitute.For<IHttpContextAccessor>();
    private readonly TestServices services = new();
    private readonly ServerJokeService service;

    public ServerJokeServiceTests()
    {
        service = new ServerJokeService(
            repository, new ContributionValidator(), http, services.Emails, services.Voters, services.Tellers, services.Networks,
            TestClock.Default, NullLogger<ServerJokeService>.Instance);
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
    public async Task GetShuffledJokesAsync_DealsTheJokesThisBrowserHasNotSeenFirst()
    {
        var jokes = Enumerable.Range(1, 20)
            .Select(i => new Joke(i, $"Q{i}", $"A{i}", "Author", "Somewhere, PA, US", new DateOnly(2004, 2, 7), JokeRating.None))
            .ToList();
        repository.GetApprovedAsync(Arg.Any<CancellationToken>()).Returns(jokes);
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{SeenCookies.Name}={SeenJokes.Encode(Enumerable.Range(1, 15))}";
        http.HttpContext.Returns(context);

        var shuffled = await service.GetShuffledJokesAsync(Token);

        shuffled.Take(5).Select(j => j.Id).Order().ShouldBe([16, 17, 18, 19, 20]);
    }

    [Fact]
    public async Task MarkSeenAsync_AddsTheJokeToTheSeenCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{SeenCookies.Name}={SeenJokes.Encode([3])}";
        http.HttpContext.Returns(context);

        await service.MarkSeenAsync(9, Token);

        var cookie = context.Response.Headers.SetCookie.ToString();
        cookie.ShouldStartWith($"{SeenCookies.Name}={SeenJokes.Encode([3, 9])};");
        cookie.ShouldContain("httponly", Case.Insensitive);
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
    public async Task ContributeAsync_TellsTheCrewAndThanksTheTeller()
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId, AuthorId, EmailConfirmed: true));

        await service.ContributeAsync(Contributions.Valid(), Token);

        var emails = services.Drain();
        emails.Select(e => (e.Kind, e.To)).ShouldBe(
            [(EmailKind.NewJoke, TestServices.Crew), (EmailKind.Received, Contributions.Email)]);
        emails.ShouldAllBe(e => e.Values[EmailTemplates.Question] == Contributions.Question);
    }

    [Fact]
    public async Task ContributeAsync_SendsNothingForABlockedTeller()
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.AuthorBlocked, null));

        await service.ContributeAsync(Contributions.Valid(), Token);

        services.Drain().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetMyRatingsAsync_IsEmptyForABrowserWithoutAVoterCookie()
    {
        http.HttpContext.Returns(new DefaultHttpContext());

        var mine = await service.GetMyRatingsAsync(Token);

        mine.ShouldBeEmpty();
        await repository.DidNotReceiveWithAnyArgs().GetRatingsByVoterAsync(default!, Token);
    }

    [Fact]
    public async Task GetMyRatingsAsync_LooksUpTheVoterInTheCookie()
    {
        http.HttpContext.Returns(services.WithVoterCookie());
        repository.GetRatingsByVoterAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<int, int> { [JokeId] = 5 });

        var mine = await service.GetMyRatingsAsync(Token);

        mine.ShouldContainKeyAndValue(JokeId, 5);
    }

    [Fact]
    public async Task RateAsync_RefusesABrowserWithoutAVoterCookie()
    {
        var context = new DefaultHttpContext();
        http.HttpContext.Returns(context);

        var rating = await service.RateAsync(JokeId, 4, Token);

        rating.ShouldBeNull();
        context.Response.Headers.SetCookie.ShouldBeEmpty();
        await repository.DidNotReceiveWithAnyArgs().RateAsync(default, default!, default, default, default, Token);
    }

    [Fact]
    public async Task RateAsync_RefusesAForgedVoterCookie()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Cookie = $"{RYAP.Web.Ratings.VoterCookies.Name}={Voters.First}";
        http.HttpContext.Returns(context);

        var rating = await service.RateAsync(JokeId, 4, Token);

        rating.ShouldBeNull();
    }

    [Fact]
    public async Task RateAsync_RatesAsTheVoterFromTheirNetwork()
    {
        var context = services.WithVoterCookie();
        context.Connection.RemoteIpAddress = HomeAddress;
        http.HttpContext.Returns(context);
        repository.RateAsync(JokeId, Arg.Any<string>(), Arg.Any<string?>(), 2, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new JokeRating(1, 2));

        var rating = await service.RateAsync(JokeId, 2, Token);

        rating.ShouldBe(new JokeRating(1, 2));
        await repository.Received(1).RateAsync(
            JokeId, services.Voters.Read(context)!, services.Networks.Of(HomeAddress), 2,
            TestClock.DefaultNow.UtcDateTime, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(RatingRules.MinStars - 1)]
    [InlineData(RatingRules.MaxStars + 1)]
    public async Task RateAsync_IgnoresStarsOutOfRange(int stars)
    {
        http.HttpContext.Returns(services.WithVoterCookie());

        var rating = await service.RateAsync(JokeId, stars, Token);

        rating.ShouldBeNull();
        await repository.DidNotReceiveWithAnyArgs().RateAsync(default, default!, default, default, default, Token);
    }

    [Fact]
    public async Task ContributeAsync_AsksANewTellerToConfirmTheirAddressFirst()
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId, AuthorId, EmailConfirmed: false));

        var result = await service.ContributeAsync(Contributions.Valid(), Token);

        result.ShouldBe(ContributionResult.ConfirmEmail);
        var email = services.Drain().ShouldHaveSingleItem();
        (email.Kind, email.To).ShouldBe((EmailKind.ConfirmEmail, Contributions.Email));
        var token = new Uri(email.Values[EmailTemplates.ConfirmUrl]).Query["?t=".Length..];
        services.Confirmations.Read(Uri.UnescapeDataString(token))
            .ShouldBe(new RYAP.Web.Tellers.AddressToConfirm(AuthorId, Contributions.Email));
        await repository.DidNotReceiveWithAnyArgs().ConfirmEmailAsync(default, default!, default, Token);
    }

    [Fact]
    public async Task ContributeAsync_TakesTheAddressOnTrustWhenEmailIsOff()
    {
        services.Notifications.ResendApiKey = null;
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId, AuthorId, EmailConfirmed: false));

        var result = await service.ContributeAsync(Contributions.Valid(), Token);

        result.ShouldBe(ContributionResult.Accepted);
        await repository.Received(1).ConfirmEmailAsync(
            AuthorId, Contributions.Email, TestClock.DefaultNow.UtcDateTime, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ContributeAsync_SavesTheTidiedJoke()
    {
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId, AuthorId, EmailConfirmed: true));
        var messy = Contributions.Valid();
        messy.Email = $"  {Contributions.Email} ";
        messy.Location = " Port Royal ,Jamaica ";
        messy.Question = "  Why did the  pirate   blush ";
        messy.Answer = " He saw the ship's bottom. ";

        await service.ContributeAsync(messy, Token);

        await repository.Received(1).SubmitAsync(
            Arg.Is<Contribution>(c => c.Email == Contributions.Email && c.Location == Contributions.Location
                && c.Question == "Why did the pirate blush?" && c.Answer == "He saw the ship's bottom!"),
            Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ContributeAsync_RemembersTheTellerInThisBrowser()
    {
        var context = new DefaultHttpContext();
        http.HttpContext.Returns(context);
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.Saved, NewJokeId, AuthorId, EmailConfirmed: true));

        await service.ContributeAsync(Contributions.Valid(), Token);

        var next = new DefaultHttpContext();
        next.Request.Headers.Cookie = context.Response.Headers.SetCookie.ToString().Split(';')[0];
        http.HttpContext.Returns(next);
        (await service.GetTellerAsync(Token)).ShouldBe(
            new Teller(Contributions.Email, Contributions.Name, Contributions.Location));
    }

    [Fact]
    public async Task ContributeAsync_DoesNotRememberATellerWhoseJokeWasADuplicate()
    {
        var context = new DefaultHttpContext();
        http.HttpContext.Returns(context);
        repository.SubmitAsync(Arg.Any<Contribution>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new SubmissionReceipt(SubmissionOutcome.DuplicateQuestion));

        await service.ContributeAsync(Contributions.Valid(), Token);

        context.Response.Headers.SetCookie.ShouldBeEmpty();
    }
}
