namespace RYAP.Core;

/// <summary>A rating is 0 to 5 stars; 0 is the skull ("walk the plank").</summary>
public static class RatingRules
{
    public const int MinStars = 0;
    public const int MaxStars = 5;

    /// <summary>
    /// How many browsers on one network (one home, one office) count toward a joke's
    /// rating. Past that, a new voter there takes the place of that network's oldest vote,
    /// so clearing cookies over and over can't stack the score.
    /// </summary>
    public const int MaxVotersPerNetwork = 3;

    public static bool IsValid(int stars) => stars is >= MinStars and <= MaxStars;
}
