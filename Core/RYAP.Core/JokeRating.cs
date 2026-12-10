namespace RYAP.Core;

/// <summary>How visitors rated a joke: how many did, and their average (0 to 5).</summary>
public sealed record JokeRating(int Count, double Average)
{
    public static JokeRating None { get; } = new(0, 0);
}
