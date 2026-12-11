namespace RYAP.UnitTests;

internal sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 9, 15, 30, 0, TimeSpan.Zero);

    public static TestClock Default => new(DefaultNow);

    public override DateTimeOffset GetUtcNow() => now;
}
