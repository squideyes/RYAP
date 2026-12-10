using System.ComponentModel.DataAnnotations;

namespace RYAP.Core;

/// <summary>
/// A joke sent in through the Contribute page. Mutable so an EditForm can bind to it;
/// the same limits are enforced server-side by <see cref="ContributionValidator"/>.
/// </summary>
public sealed class Contribution
{
    public const string BadEmail = "That email address don't look right (e.g. anne@example.com).";
    public const string BadLocation = "Give yer home port as Town, State or Town, Country (e.g. New York, NY).";

    [Required(ErrorMessage = "A valid email must be supplied.")]
    [RegularExpression(ContributionRules.EmailPattern, ErrorMessage = BadEmail)]
    [StringLength(ContributionRules.EmailMax, MinimumLength = ContributionRules.EmailMin, ErrorMessage = BadEmail)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "A first and last name must be supplied!")]
    [StringLength(ContributionRules.NameMax, MinimumLength = ContributionRules.NameMin,
        ErrorMessage = "A first and last name must be supplied!")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = BadLocation)]
    [Display(Name = "From")]
    [RegularExpression(ContributionRules.LocationPattern, ErrorMessage = BadLocation)]
    [StringLength(ContributionRules.LocationMax, MinimumLength = ContributionRules.LocationMin, ErrorMessage = BadLocation)]
    public string Location { get; set; } = "";

    [Required(ErrorMessage = "The setup is required.")]
    [Display(Name = "Setup")]
    [StringLength(ContributionRules.QuestionMax, MinimumLength = ContributionRules.QuestionMin)]
    public string Question { get; set; } = "";

    [Required(ErrorMessage = "The zinger is required.")]
    [Display(Name = "Zinger")]
    [StringLength(ContributionRules.AnswerMax, MinimumLength = ContributionRules.AnswerMin)]
    public string Answer { get; set; } = "";

    /// <summary>Honeypot: hidden from people, so anything typed here came from a bot.</summary>
    public string? Website { get; set; }

    /// <summary>
    /// A copy ready to check and save: every field trimmed, the home port's parts joined by
    /// ", ", the setup ending in "?" and the zinger in "!".
    /// </summary>
    public Contribution Tidied() => new()
    {
        Email = JokeText.Clean(Email),
        Name = JokeText.Clean(Name),
        Location = JokeText.Location(Location),
        Question = JokeText.Setup(Question),
        Answer = JokeText.Zinger(Answer),
        Website = Website
    };
}
