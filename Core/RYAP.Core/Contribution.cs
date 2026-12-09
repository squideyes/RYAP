using System.ComponentModel.DataAnnotations;

namespace RYAP.Core;

/// <summary>
/// A joke sent in through the Contribute page. Mutable so an EditForm can bind to it;
/// the same limits are enforced server-side by <see cref="ContributionValidator"/>.
/// </summary>
public sealed class Contribution
{
    [Required(ErrorMessage = "A valid email must be supplied.")]
    [EmailAddress(ErrorMessage = "The email address is invalid.")]
    [StringLength(ContributionRules.EmailMax, MinimumLength = ContributionRules.EmailMin)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "A first and last name must be supplied!")]
    [StringLength(ContributionRules.NameMax, MinimumLength = ContributionRules.NameMin,
        ErrorMessage = "A first and last name must be supplied!")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "A location must be supplied (i.e. New York, NY).")]
    [Display(Name = "From")]
    [StringLength(ContributionRules.LocationMax, MinimumLength = ContributionRules.LocationMin,
        ErrorMessage = "A location must be supplied (i.e. New York, NY).")]
    public string Location { get; set; } = "";

    [Required(ErrorMessage = "The setup is required.")]
    [Display(Name = "Setup")]
    [StringLength(ContributionRules.QuestionMax, MinimumLength = ContributionRules.QuestionMin)]
    public string Question { get; set; } = "";

    [Required(ErrorMessage = "The answer is required.")]
    [StringLength(ContributionRules.AnswerMax, MinimumLength = ContributionRules.AnswerMin)]
    public string Answer { get; set; } = "";

    /// <summary>Honeypot: hidden from people, so anything typed here came from a bot.</summary>
    public string? Website { get; set; }
}
