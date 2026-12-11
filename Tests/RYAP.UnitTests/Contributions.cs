using RYAP.Core;

namespace RYAP.UnitTests;

internal static class Contributions
{
    public const string Email = "bluebeard@example.com";
    public const string Name = "Captain Bluebeard";
    public const string Location = "Port Royal, Jamaica";
    public const string Question = "What is a pirate's favourite letter?";
    public const string Answer = "Ye'd think it be R, but his first love be the C!";

    /// <summary>A seeded joke's setup, in different case, to hit the unique index.</summary>
    public const string SeededQuestionDifferentCase = "WHERE DID THE PIRATE HIDE HIS BOAT?";

    /// <summary>The 75 jokes from 2016 plus the 53 added in December 2026.</summary>
    public const int SeededJokeCount = 128;

    public const int AnonymousJokeCount = 53;

    public static Contribution Valid(string question = Question, string email = Email) => new()
    {
        Email = email,
        Name = Name,
        Location = Location,
        Question = question,
        Answer = Answer
    };
}
