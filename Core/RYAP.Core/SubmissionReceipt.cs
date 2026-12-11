namespace RYAP.Core;

/// <summary>
/// What the store did with a contribution. A saved joke comes with its id and its teller's,
/// and whether the teller has confirmed their email address yet.
/// </summary>
public sealed record SubmissionReceipt(
    SubmissionOutcome Outcome, int? JokeId = null, int? AuthorId = null, bool EmailConfirmed = false);
