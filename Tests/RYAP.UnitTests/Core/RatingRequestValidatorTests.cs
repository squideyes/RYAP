using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class RatingRequestValidatorTests
{
    private readonly RatingRequestValidator validator = new();

    [Theory]
    [InlineData(RatingRules.MinStars)]
    [InlineData(3)]
    [InlineData(RatingRules.MaxStars)]
    public void Validate_AcceptsZeroToFiveStars(int stars)
    {
        var result = validator.Validate(new RatingRequest(stars));

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(RatingRules.MinStars - 1)]
    [InlineData(RatingRules.MaxStars + 1)]
    public void Validate_RefusesAnythingElse(int stars)
    {
        var result = validator.Validate(new RatingRequest(stars));

        result.IsValid.ShouldBeFalse();
    }
}
