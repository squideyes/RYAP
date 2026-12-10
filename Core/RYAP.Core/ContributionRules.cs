namespace RYAP.Core;

public static class ContributionRules
{
    public const int EmailMin = 6;
    public const int EmailMax = 50;
    public const int NameMin = 5;
    public const int NameMax = 50;
    public const int LocationMin = 10;
    public const int LocationMax = 50;
    public const int QuestionMin = 5;
    public const int QuestionMax = 100;
    public const int AnswerMin = 5;
    public const int AnswerMax = 200;

    /// <summary>
    /// name@domain.tld: no spaces, no doubled or end dots before the @, and a domain with at
    /// least one dot and a letters-only ending. Spaces at either end are allowed, since they're
    /// trimmed before saving.
    /// </summary>
    public const string EmailPattern =
        """^\s*[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@([A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,}\s*$""";

    /// <summary>
    /// "Town, Region" or "Town, Region, Country" (New York, NY; St. John's, NL, CA). Each part
    /// starts with a letter and holds letters, spaces, dots, hyphens and apostrophes.
    /// </summary>
    public const string LocationPattern =
        """^\s*\p{L}[\p{L}\p{M} .'’-]*[\p{L}\p{M}.](\s*,\s*\p{L}[\p{L}\p{M} .'’-]*[\p{L}\p{M}.]){1,2}\s*$""";
}
