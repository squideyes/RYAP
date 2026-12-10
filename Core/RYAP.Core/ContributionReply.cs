namespace RYAP.Core;

/// <summary>
/// The body of a 202 from the contributions API. <paramref name="ConfirmEmail"/> is true when
/// the joke waits for its teller to click the link just emailed to them.
/// </summary>
public sealed record ContributionReply(bool ConfirmEmail);
