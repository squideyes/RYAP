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

    [Theory]
    [InlineData("anne@example")]
    [InlineData("anne bonny@example.com")]
    [InlineData("anne@@example.com")]
    [InlineData(".anne@example.com")]
    [InlineData("anne..bonny@example.com")]
    [InlineData("anne@example.c0m")]
    [InlineData("anne@-example.com")]
    public void Validate_RejectsAMalformedEmail(string email)
    {
        var contribution = Contributions.Valid();
        contribution.Email = email;

        var result = validator.Validate(contribution);

        result.Errors.ShouldContain(e => e.PropertyName == nameof(Contribution.Email));
    }

    [Theory]
    [InlineData("anne.bonny@example.com")]
    [InlineData("anne+jokes@mail.example.co.uk")]
    [InlineData("o'malley@example.ie")]
    public void Validate_AcceptsAWellFormedEmail(string email)
    {
        var contribution = Contributions.Valid();
        contribution.Email = email;

        validator.Validate(contribution).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("The Seven Seas")]
    [InlineData("New York NY 10001")]
    [InlineData("New York, NY, US, Earth")]
    [InlineData("12 Main St, Boston")]
    [InlineData("New York, , NY")]
    [InlineData("<b>Tortuga</b>, Haiti")]
    public void Validate_RejectsAHomePortThatIsNotTownAndRegion(string location)
    {
        var contribution = Contributions.Valid();
        contribution.Location = location;

        var result = validator.Validate(contribution);

        result.Errors.ShouldContain(e => e.PropertyName == nameof(Contribution.Location));
    }

    [Theory]
    [InlineData("New York, NY")]
    [InlineData("Drexel Hill, PA, US")]
    [InlineData("St. John's, NL, CA")]
    [InlineData("Wilkes-Barre, PA")]
    [InlineData("Saint-Étienne, France")]
    [InlineData("O’Fallon, IL, US")]
    public void Validate_AcceptsATownAndRegion(string location)
    {
        var contribution = Contributions.Valid();
        contribution.Location = location;

        validator.Validate(contribution).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Tidied_TrimsEveryFieldAndPunctuatesTheJoke()
    {
        var contribution = new Contribution
        {
            Email = " anne@example.com ",
            Name = " Anne  Bonny ",
            Location = "Nassau ,Bahamas",
            Question = " Why did the pirate blush ",
            Answer = "He saw the ship's bottom.",
            Website = "bot"
        };

        var tidied = contribution.Tidied();

        tidied.ShouldBeEquivalentTo(new Contribution
        {
            Email = "anne@example.com",
            Name = "Anne Bonny",
            Location = "Nassau, Bahamas",
            Question = "Why did the pirate blush?",
            Answer = "He saw the ship's bottom!",
            Website = "bot"
        });
    }
}
