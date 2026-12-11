namespace RYAP.Core;

/// <summary>A joke as a moderator sees it, whatever its status, with how visitors rated it.</summary>
public sealed record ModeratedJoke(
    int Id,
    string Question,
    string Answer,
    string AuthorName,
    string AuthorLocation,
    string? AuthorEmail,
    DateOnly AddedOn,
    JokeStatus Status,
    JokeRating Rating);
