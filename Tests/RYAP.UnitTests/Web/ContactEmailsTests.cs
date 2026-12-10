using Microsoft.Extensions.Options;
using RYAP.Core.Email;
using RYAP.Web.Notifications;

namespace RYAP.UnitTests.Web;

public sealed class ContactEmailsTests
{
    private const string Name = "Anne Bonny";
    private const string Email = "anne@example.com";
    private const string Message = "Me joke has a typo.\nCan ye fix it?";

    private readonly TestServices services = new();

    private ContactEmails Contact => new(services.Queue, Options.Create(services.Notifications));

    [Fact]
    public void Send_PassesTheMessageToTheCrew()
    {
        Contact.Send(Name, Email, Message).ShouldBeTrue();

        var email = services.Drain().ShouldHaveSingleItem();
        email.Kind.ShouldBe(EmailKind.Message);
        email.To.ShouldBe(TestServices.Crew);
        email.Values[EmailTemplates.SenderName].ShouldBe(Name);
        email.Values[EmailTemplates.SenderEmail].ShouldBe(Email);
        email.Values[EmailTemplates.Message].ShouldBe(Message);
    }

    [Fact]
    public void Send_MakesRepliesGoToTheSender()
    {
        Contact.Send(Name, $" {Email} ", Message);

        services.Drain().ShouldHaveSingleItem().ReplyTo.ShouldBe(Email);
    }

    [Fact]
    public void Send_GivesEachMessageItsOwnKey()
    {
        Contact.Send(Name, Email, Message);
        Contact.Send(Name, Email, Message);

        services.Drain().Select(e => e.IdempotencyKey).Distinct().Count().ShouldBe(2);
    }

    [Fact]
    public void Send_RefusesWhenThereIsNoCrewAddress()
    {
        services.Notifications.To = null;

        Contact.CanSend.ShouldBeFalse();
        Contact.Send(Name, Email, Message).ShouldBeFalse();
        services.Drain().ShouldBeEmpty();
    }

    [Fact]
    public void Send_RefusesWhenEmailIsOff()
    {
        services.Notifications.ResendApiKey = null;

        Contact.Send(Name, Email, Message).ShouldBeFalse();
        services.Drain().ShouldBeEmpty();
    }
}
