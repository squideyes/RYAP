namespace RYAP.Core;

/// <summary>A rating is 0 to 5 stars; 0 is the skull ("walk the plank").</summary>
public static class RatingRules
{
    public const int MinStars = 0;
    public const int MaxStars = 5;

    public static bool IsValid(int stars) => stars is >= MinStars and <= MaxStars;
}
