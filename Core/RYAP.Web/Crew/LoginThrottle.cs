using System.Collections.Concurrent;

namespace RYAP.Web.Crew;

/// <summary>
/// After a few wrong guesses from one address, sign-in is shut to it for a while, so the
/// roster's passwords can't be guessed at speed.
/// </summary>
internal sealed class LoginThrottle(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<string, (int Failures, DateTimeOffset Since)> attempts = new();

    public bool IsLockedOut(string address) =>
        attempts.TryGetValue(address, out var entry)
        && entry.Failures >= MaxFailures
        && clock.GetUtcNow() - entry.Since < LockoutTime;

    public void Failed(string address) =>
        attempts.AddOrUpdate(address,
            _ => (1, clock.GetUtcNow()),
            (_, entry) => clock.GetUtcNow() - entry.Since >= LockoutTime ? (1, clock.GetUtcNow()) : (entry.Failures + 1, entry.Since));

    public void Succeeded(string address) => attempts.TryRemove(address, out _);
}
