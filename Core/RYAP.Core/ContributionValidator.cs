using FluentValidation;

namespace RYAP.Core;

public sealed class ContributionValidator : AbstractValidator<Contribution>
{
    public ContributionValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress()
            .Length(ContributionRules.EmailMin, ContributionRules.EmailMax);

        RuleFor(c => c.Name).NotEmpty()
            .Length(ContributionRules.NameMin, ContributionRules.NameMax);

        RuleFor(c => c.Location).NotEmpty()
            .Length(ContributionRules.LocationMin, ContributionRules.LocationMax);

        RuleFor(c => c.Question).NotEmpty()
            .Length(ContributionRules.QuestionMin, ContributionRules.QuestionMax);

        RuleFor(c => c.Answer).NotEmpty()
            .Length(ContributionRules.AnswerMin, ContributionRules.AnswerMax);

        RuleFor(c => c.Website).Empty();
    }
}
