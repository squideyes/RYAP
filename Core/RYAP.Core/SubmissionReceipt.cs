namespace RYAP.Core;

/// <summary>What the store did with a contribution, and the new joke's id when it saved one.</summary>
public sealed record SubmissionReceipt(SubmissionOutcome Outcome, int? JokeId = null);
