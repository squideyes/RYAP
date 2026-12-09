namespace RYAP.Core;

public sealed record PendingJoke(
    int Id,
    string Question,
    string Answer,
    string AuthorName,
    string AuthorLocation,
    string? AuthorEmail,
    DateTime SubmittedOnUtc);
