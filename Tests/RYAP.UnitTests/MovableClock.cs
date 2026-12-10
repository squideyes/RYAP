namespace RYAP.UnitTests;

/// <summary>A clock the test moves on by hand.</summary>
internal sealed class MovableClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestClock.DefaultNow;

    public override DateTimeOffset GetUtcNow() => Now;
}
