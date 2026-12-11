using RYAP.Core.Email;

namespace RYAP.UnitTests.Core;

public sealed class EmailRendererTests
{
    private const string Sneaky = "Why <b>did</b> the pirate?";

    private static readonly Dictionary<string, string> Values = new()
    {
        [EmailTemplates.AuthorName] = Contributions.Name,
        [EmailTemplates.Question] = Sneaky,
        [EmailTemplates.SiteUrl] = "https://ryouapirate.test/"
    };

    [Fact]
    public void Render_FillsThePlaceholders()
    {
        var email = EmailRenderer.Render(new("Ahoy {{AuthorName}}", "Q: {{ Question }}"), Values);

        email.Subject.ShouldBe($"Ahoy {Contributions.Name}");
        email.Text.ShouldBe($"Q: {Sneaky}");
    }

    [Fact]
    public void Render_LeavesAnUnknownPlaceholderAsWritten()
    {
        var email = EmailRenderer.Render(new("Hi", "Hello {{Nobody}}"), Values);

        email.Text.ShouldBe("Hello {{Nobody}}");
    }

    [Fact]
    public void Render_EncodesWordingAndValuesInTheHtml()
    {
        var email = EmailRenderer.Render(new("Hi", "<i>Ahoy</i> {{Question}}"), Values);

        email.Html.ShouldContain("&lt;i&gt;Ahoy&lt;/i&gt;");
        email.Html.ShouldContain("Why &lt;b&gt;did&lt;/b&gt; the pirate?");
        email.Html.ShouldNotContain("<b>");
    }

    [Fact]
    public void Render_MakesParagraphsLineBreaksAndLinks()
    {
        var email = EmailRenderer.Render(new("Hi", "One\ntwo\n\nSee {{SiteUrl}}."), Values);

        email.Html.ShouldContain("<p>One<br />\ntwo</p>");
        email.Html.ShouldContain("href=\"https://ryouapirate.test/\"");
        email.Html.ShouldContain("</a>.</p>");
        email.Text.ShouldBe("One\ntwo\n\nSee https://ryouapirate.test/.");
    }

    [Fact]
    public void Render_KeepsAValuesOwnLineBreaksInTheHtml()
    {
        var email = EmailRenderer.Render(new("Hi", "{{Message}}"), new Dictionary<string, string>
        {
            [EmailTemplates.Message] = "Ahoy,\r\nme joke has a typo.\n\nThanks!"
        });

        email.Html.ShouldContain("<p>Ahoy,<br />\nme joke has a typo.</p>\n<p>Thanks!</p>");
        email.Text.ShouldBe("Ahoy,\nme joke has a typo.\n\nThanks!");
    }

    [Fact]
    public void Render_LaysOutTheWordingsMarkdown()
    {
        var email = EmailRenderer.Render(new("Hi", "**Q:** {{Question}}\n\n- one\n- *two*"), Values);

        email.Html.ShouldContain("<strong>Q:</strong>");
        email.Html.ShouldContain("<li><em>two</em></li>");
        email.Text.ShouldBe($"Q: {Sneaky}\n\n- one\n- two");
    }

    [Fact]
    public void Render_ShowsAValuesMarkdownAsWritten()
    {
        const string starry = "# Why *did* the [pirate](https://evil.test) say `arr`?\n1. Because";

        var email = EmailRenderer.Render(new("Hi", "{{Question}}"), new Dictionary<string, string>
        {
            [EmailTemplates.Question] = starry
        });

        email.Html.ShouldNotContain("<em>");
        email.Html.ShouldNotContain("<h1>");
        email.Html.ShouldNotContain("<ol>");
        email.Html.ShouldNotContain("evil.test\"");
        email.Text.ShouldBe(starry);
    }

    [Fact]
    public void Render_LinksAPlaceholderAddressFromWords()
    {
        var email = EmailRenderer.Render(new("Hi", "[Come aboard]({{SiteUrl}})"), Values);

        email.Html.ShouldContain("href=\"https://ryouapirate.test/\"");
        email.Html.ShouldContain(">Come aboard</a>");
        email.Text.ShouldBe("Come aboard (https://ryouapirate.test/)");
    }

    [Fact]
    public void Render_ColoursTheLinks()
    {
        var email = EmailRenderer.Render(new("Hi", "See https://ryouapirate.test/jokes"), Values);

        email.Html.ShouldContain("<a style=\"color:#b8262c\" href=\"https://ryouapirate.test/jokes\"");
    }

    [Fact]
    public void Render_KeepsTheSubjectOnOneLine()
    {
        var email = EmailRenderer.Render(new("{{Question}}", "x"), new Dictionary<string, string>
        {
            [EmailTemplates.Question] = "Line one\nline two"
        });

        email.Subject.ShouldBe("Line one line two");
    }

    [Theory]
    [InlineData(EmailKind.NewJoke)]
    [InlineData(EmailKind.Received)]
    [InlineData(EmailKind.Approved)]
    [InlineData(EmailKind.Rejected)]
    [InlineData(EmailKind.Message)]
    [InlineData(EmailKind.ConfirmEmail)]
    public void Default_UsesOnlyPlaceholdersItsKindOffers(EmailKind kind)
    {
        var offered = EmailTemplates.Placeholders(kind).Select(p => p.Name).ToDictionary(name => name, _ => "x");
        var wording = EmailTemplates.Default(kind);

        var email = EmailRenderer.Render(wording, offered);

        email.Subject.ShouldNotContain("{{");
        email.Text.ShouldNotContain("{{");
    }
}
