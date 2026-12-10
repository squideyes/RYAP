namespace RYAP.Core;

/// <summary>A joke as a moderator sees it, whatever its status.</summary>
public sealed record ModeratedJoke(
    int Id,
    string Question,
    string Answer,
    string AuthorName,
    string AuthorLocation,
    JokeStatus Status);
