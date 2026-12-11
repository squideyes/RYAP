namespace RYAP.Core;

public sealed record Joke(
    int Id,
    string Question,
    string Answer,
    string AuthorName,
    string AuthorLocation,
    DateOnly AddedOn,
    JokeRating Rating);
