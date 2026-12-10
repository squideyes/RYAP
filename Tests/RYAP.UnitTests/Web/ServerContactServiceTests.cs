using Microsoft.Extensions.Options;
using RYAP.Core;
using RYAP.UnitTests.Core;
using RYAP.Web.Contact;
using RYAP.Web.Notifications;

namespace RYAP.UnitTests.Web;

public sealed class ServerContactServiceTests
{
    private readonly TestServices services = new();

    private ServerContactService Contact =>
        new(new ContactEmails(services.Queue, Options.Create(services.Notifications)));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendAsync_QueuesTheMessageForTheCrew()
    {
        var result = await Contact.SendAsync(ContactMessageValidatorTests.Valid(), Token);

        result.ShouldBe(ContactResult.Sent);
        services.Drain().ShouldHaveSingleItem().To.ShouldBe(TestServices.Crew);
    }

    [Fact]
    public async Task SendAsync_ThanksABotButSendsNothing()
    {
        var message = ContactMessageValidatorTests.Valid();
        message.Website = "https://spam.example";

        var result = await Contact.SendAsync(message, Token);

        result.ShouldBe(ContactResult.Sent);
        services.Drain().ShouldBeEmpty();
    }

    [Fact]
    public async Task SendAsync_SaysSoWhenEmailIsOff()
    {
        services.Notifications.ResendApiKey = null;

        var result = await Contact.SendAsync(ContactMessageValidatorTests.Valid(), Token);

        result.ShouldBe(ContactResult.Unavailable);
    }
}
