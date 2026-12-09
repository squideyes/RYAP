using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class ContributionValidatorTests
{
    private readonly ContributionValidator validator = new();

    [Fact]
    public void Validate_AcceptsAWellFormedContribution()
    {
        var result = validator.Validate(Contributions.Valid());

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_RejectsAFilledHoneypot()
    {
        var contribution = Contributions.Valid();
        contribution.Website = "http://spam.example";

        var result = validator.Validate(contribution);

        result.Errors.ShouldContain(e => e.PropertyName == nameof(Contribution.Website));
    }

    [Theory]
    [InlineData(nameof(Contribution.Email), "not-an-email")]
    [InlineData(nameof(Contribution.Name), "Al")]
    [InlineData(nameof(Contribution.Location), "NYC")]
    [InlineData(nameof(Contribution.Question), "Why")]
    [InlineData(nameof(Contribution.Answer), "")]
    public void Validate_RejectsFieldsOutsideTheRules(string property, string value)
    {
        var contribution = Contributions.Valid();
        typeof(Contribution).GetProperty(property)!.SetValue(contribution, value);

        var result = validator.Validate(contribution);

        result.Errors.ShouldContain(e => e.PropertyName == property);
    }

    [Fact]
    public void Validate_RejectsAnOverlongAnswer()
    {
        var contribution = Contributions.Valid();
        contribution.Answer = new string('R', ContributionRules.AnswerMax + 1);

        var result = validator.Validate(contribution);

        result.Errors.ShouldContain(e => e.PropertyName == nameof(Contribution.Answer));
    }
}
