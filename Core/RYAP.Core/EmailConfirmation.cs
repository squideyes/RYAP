namespace RYAP.Core;

/// <summary>
/// A teller's address after their confirm link was used. <paramref name="Held"/> holds the
/// jokes that were waiting on it, to pass on to the crew now; it's empty when the address was
/// already confirmed.
/// </summary>
public sealed record EmailConfirmation(string AuthorName, bool NewlyConfirmed, IReadOnlyList<PendingJoke> Held);
