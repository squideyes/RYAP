using FluentValidation;

namespace RYAP.Core;

/// <summary>Checks a contribution after <see cref="Contribution.Tidied"/>.</summary>
public sealed class ContributionValidator : AbstractValidator<Contribution>
{
    public ContributionValidator()
    {
        RuleFor(c => c.Email).NotEmpty()
            .Length(ContributionRules.EmailMin, ContributionRules.EmailMax)
            .Matches(ContributionRules.EmailPattern).WithMessage(Contribution.BadEmail);

        RuleFor(c => c.Name).NotEmpty()
            .Length(ContributionRules.NameMin, ContributionRules.NameMax);

        RuleFor(c => c.Location).NotEmpty()
            .Length(ContributionRules.LocationMin, ContributionRules.LocationMax)
            .Matches(ContributionRules.LocationPattern).WithMessage(Contribution.BadLocation);

        RuleFor(c => c.Question).NotEmpty()
            .Length(ContributionRules.QuestionMin, ContributionRules.QuestionMax);

        RuleFor(c => c.Answer).NotEmpty()
            .Length(ContributionRules.AnswerMin, ContributionRules.AnswerMax);

        RuleFor(c => c.Website).Empty();
    }
}
