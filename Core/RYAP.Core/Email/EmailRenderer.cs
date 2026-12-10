using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace RYAP.Core.Email;

/// <summary>Fills a template's placeholders and lays it out as both plain text and HTML.</summary>
public static partial class EmailRenderer
{
    public static RenderedEmail Render(EmailTemplate template, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);

        var subject = Fill(template.Subject, values, value => value).ReplaceLineEndings(" ").Trim();
        var text = Fill(template.Body, values, value => value).ReplaceLineEndings("\n").Trim();

        return new RenderedEmail(subject, Html(template.Body, values), text);
    }

    /// <summary>Unknown placeholders are left as written, so a typo shows rather than vanishing.</summary>
    private static string Fill(string template, IReadOnlyDictionary<string, string> values, Func<string, string> encode) =>
        Placeholder().Replace(template, match =>
            values.TryGetValue(match.Groups[1].Value, out var value) ? encode(value) : match.Value);

    private static string Html(string body, IReadOnlyDictionary<string, string> values)
    {
        // Encode the wording and the values separately, so a value can't inject markup. A value's
        // own line breaks (a Contact message's, say) stay, as line breaks and paragraphs.
        var encoded = Fill(WebUtility.HtmlEncode(body.ReplaceLineEndings("\n").Trim()), values,
            value => WebUtility.HtmlEncode(value.ReplaceLineEndings("\n")));

        var html = new StringBuilder("<div style=\"font-family:Georgia,serif;font-size:16px;line-height:1.5;color:#1d1d1b\">");

        foreach (var paragraph in Paragraphs().Split(encoded))
        {
            if (paragraph.Length == 0)
                continue;

            var linked = Link().Replace(paragraph, m => $"<a href=\"{m.Value}\" style=\"color:#b8262c\">{m.Value}</a>");
            html.Append("<p>").Append(linked.Replace("\n", "<br>", StringComparison.Ordinal)).Append("</p>");
        }

        return html.Append("</div>").ToString();
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z]+)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex Paragraphs();

    [GeneratedRegex(@"https?://[^\s<]+[^\s<.,;:!?)]")]
    private static partial Regex Link();
}
