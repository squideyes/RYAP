using RYAP.Web.Crew;

namespace RYAP.UnitTests.Web.Crew;

public sealed class LoginThrottleTests
{
    private const string Address = "203.0.113.7";
    private const string OtherAddress = "198.51.100.1";

    private readonly MovableClock clock = new();
    private readonly LoginThrottle throttle;

    public LoginThrottleTests() => throttle = new LoginThrottle(clock);

    [Fact]
    public void IsLockedOut_AfterTooManyWrongGuesses()
    {
        FailMaxTimes(Address);

        throttle.IsLockedOut(Address).ShouldBeTrue();
        throttle.IsLockedOut(OtherAddress).ShouldBeFalse();
    }

    [Fact]
    public void IsLockedOut_NotBeforeTheLimit()
    {
        for (var i = 1; i < LoginThrottle.MaxFailures; i++)
            throttle.Failed(Address);

        throttle.IsLockedOut(Address).ShouldBeFalse();
    }

    [Fact]
    public void IsLockedOut_EndsAfterTheLockoutTime()
    {
        FailMaxTimes(Address);

        clock.Now += LoginThrottle.LockoutTime;

        throttle.IsLockedOut(Address).ShouldBeFalse();
    }

    [Fact]
    public void Succeeded_ClearsTheCount()
    {
        for (var i = 1; i < LoginThrottle.MaxFailures; i++)
            throttle.Failed(Address);

        throttle.Succeeded(Address);
        throttle.Failed(Address);

        throttle.IsLockedOut(Address).ShouldBeFalse();
    }

    private void FailMaxTimes(string address)
    {
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
            throttle.Failed(address);
    }

    private sealed class MovableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = TestClock.DefaultNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
