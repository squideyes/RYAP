using FluentValidation;

namespace RYAP.Core;

public sealed class RatingRequestValidator : AbstractValidator<RatingRequest>
{
    public RatingRequestValidator()
    {
        RuleFor(r => r.Stars).InclusiveBetween(RatingRules.MinStars, RatingRules.MaxStars);
    }
}
