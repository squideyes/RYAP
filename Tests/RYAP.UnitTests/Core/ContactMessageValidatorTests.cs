using RYAP.Core;

namespace RYAP.UnitTests.Core;

public sealed class ContactMessageValidatorTests
{
    private readonly ContactMessageValidator validator = new();

    [Fact]
    public void Validate_AcceptsAWellFormedMessage()
    {
        var result = validator.Validate(Valid());

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(nameof(ContactMessage.Name), "A")]
    [InlineData(nameof(ContactMessage.Email), "not-an-email")]
    [InlineData(nameof(ContactMessage.Email), "")]
    [InlineData(nameof(ContactMessage.Message), "Ahoy")]
    public void Validate_RejectsFieldsOutsideTheRules(string property, string value)
    {
        var message = Valid();
        typeof(ContactMessage).GetProperty(property)!.SetValue(message, value);

        var result = validator.Validate(message);

        result.Errors.ShouldContain(e => e.PropertyName == property);
    }

    [Fact]
    public void Validate_RejectsAMessageThatsTooLong()
    {
        var message = Valid();
        message.Message = new string('R', ContactMessage.MessageMax + 1);

        var result = validator.Validate(message);

        result.Errors.ShouldContain(e => e.PropertyName == nameof(ContactMessage.Message));
    }

    internal static ContactMessage Valid() => new()
    {
        Name = "Anne Bonny",
        Email = "anne@example.com",
        Message = "Me joke about the parrot has a typo in it."
    };
}
