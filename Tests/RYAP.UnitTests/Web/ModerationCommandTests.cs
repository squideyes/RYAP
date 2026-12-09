using NSubstitute;
using RYAP.Core;
using RYAP.Web.Admin;

namespace RYAP.UnitTests.Web;

public sealed class ModerationCommandTests : IDisposable
{
    private const int JokeId = 76;

    private readonly IJokeRepository repository = Substitute.For<IJokeRepository>();
    private readonly StringWriter output = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("jokes", true)]
    [InlineData("JOKES", true)]
    [InlineData("--urls", false)]
    public void Matches_OnlyTheJokesVerb(string first, bool expected)
    {
        ModerationCommand.Matches([first, "list"]).ShouldBe(expected);
    }

    [Fact]
    public async Task RunAsync_ListsPendingJokes()
    {
        repository.GetSubmittedAsync(Arg.Any<CancellationToken>()).Returns([
            new PendingJoke(JokeId, Contributions.Question, Contributions.Answer, Contributions.Name,
                Contributions.Location, Contributions.Email, TestClock.DefaultNow.UtcDateTime)
        ]);

        var exitCode = await RunAsync("jokes", "list");

        exitCode.ShouldBe(0);
        output.ToString().ShouldContain($"#{JokeId}  2026-12-09 15:30Z  {Contributions.Name}");
        output.ToString().ShouldContain(Contributions.Question);
    }

    [Theory]
    [InlineData("approve", JokeStatus.Approved)]
    [InlineData("reject", JokeStatus.Rejected)]
    public async Task RunAsync_SetsTheStatus(string verb, JokeStatus status)
    {
        repository.SetStatusAsync(JokeId, status, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(true);

        var exitCode = await RunAsync("jokes", verb, JokeId.ToString(System.Globalization.CultureInfo.InvariantCulture));

        exitCode.ShouldBe(0);
        output.ToString().ShouldContain($"Joke {JokeId} is now {status}.");
    }

    [Fact]
    public async Task RunAsync_FailsForAnUnknownJoke()
    {
        var exitCode = await RunAsync("jokes", "approve", "12345");

        exitCode.ShouldBe(1);
    }

    [Theory]
    [InlineData("jokes")]
    [InlineData("jokes", "approve")]
    [InlineData("jokes", "approve", "x")]
    [InlineData("jokes", "delete", "1")]
    public async Task RunAsync_PrintsUsageForBadArguments(params string[] args)
    {
        var exitCode = await RunAsync(args);

        exitCode.ShouldBe(2);
        output.ToString().ShouldStartWith("Usage:");
    }

    public void Dispose() => output.Dispose();

    private Task<int> RunAsync(params string[] args) =>
        ModerationCommand.RunAsync(args, repository, TestClock.Default, output, Token);
}
