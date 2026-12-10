using RYAP.Web.Contact;

namespace RYAP.UnitTests.Web.Contact;

public sealed class ContactThrottleTests
{
    private const string Address = "203.0.113.7";
    private const string OtherAddress = "198.51.100.1";

    private readonly MovableClock clock = new();
    private readonly ContactThrottle throttle;

    public ContactThrottleTests() => throttle = new ContactThrottle(clock);

    [Fact]
    public void TryTake_AllowsAFewMessages()
    {
        var allowed = Enumerable.Range(0, ContactThrottle.MaxMessages).Select(_ => throttle.TryTake(Address));

        allowed.ShouldAllBe(ok => ok);
    }

    [Fact]
    public void TryTake_RefusesOneTooMany()
    {
        TakeAll(Address);

        throttle.TryTake(Address).ShouldBeFalse();
    }

    [Fact]
    public void TryTake_CountsEachAddressApart()
    {
        TakeAll(Address);

        throttle.TryTake(OtherAddress).ShouldBeTrue();
    }

    [Fact]
    public void TryTake_AllowsMoreOnceTheWindowHasPassed()
    {
        TakeAll(Address);

        clock.Now += ContactThrottle.Window;

        throttle.TryTake(Address).ShouldBeTrue();
    }

    private void TakeAll(string address)
    {
        for (var i = 0; i < ContactThrottle.MaxMessages; i++)
            throttle.TryTake(address);
    }
}
