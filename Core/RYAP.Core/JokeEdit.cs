namespace RYAP.Core;

/// <summary>
/// A moderator's changes to a joke. The name and home belong to its teller, so changing them
/// changes them on every joke that teller sent in.
/// </summary>
public sealed record JokeEdit(int Id, string Question, string Answer, string AuthorName, string AuthorLocation);
