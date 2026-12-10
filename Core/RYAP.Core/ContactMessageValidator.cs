using FluentValidation;

namespace RYAP.Core;

/// <summary>The Contact sheet's limits, checked on the server. The honeypot is the endpoint's to judge.</summary>
public sealed class ContactMessageValidator : AbstractValidator<ContactMessage>
{
    public ContactMessageValidator()
    {
        RuleFor(m => m.Name).NotEmpty()
            .Length(ContactMessage.NameMin, ContactMessage.NameMax);

        RuleFor(m => m.Email).NotEmpty().EmailAddress()
            .MaximumLength(ContactMessage.EmailMax);

        RuleFor(m => m.Message).NotEmpty()
            .Length(ContactMessage.MessageMin, ContactMessage.MessageMax);
    }
}
