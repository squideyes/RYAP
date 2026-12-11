using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace RYAP.Core.Email;

/// <summary>
/// Fills a template's placeholders and lays its Markdown out as both HTML and plain text. A single
/// line break stays a line break, as in the plain wording the templates started with, and a web
/// address becomes a link on its own.
/// </summary>
public static partial class EmailRenderer
{
    private const string LinkStyle = "color:#b8262c";

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UseSoftlineBreakAsHardlineBreak()
        .UseAutoLinks()
        .Build();

    public static RenderedEmail Render(EmailTemplate template, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);

        var subject = Fill(template.Subject, values, value => value).ReplaceLineEndings(" ").Trim();

        // The values go in as Markdown that can only mean themselves, so a joke with a * or a <b>
        // in it reads as written and can't restyle the email or slip markup into it.
        var markdown = Fill(template.Body.ReplaceLineEndings("\n").Trim(), values, Literal);
        var document = Markdown.Parse(markdown, Pipeline);

        return new RenderedEmail(subject, Html(document), PlainText.Write(document));
    }

    /// <summary>Unknown placeholders are left as written, so a typo shows rather than vanishing.</summary>
    private static string Fill(string template, IReadOnlyDictionary<string, string> values, Func<string, string> encode) =>
        Placeholder().Replace(template, match =>
            values.TryGetValue(match.Groups[1].Value, out var value) ? encode(value) : match.Value);

    /// <summary>
    /// A value as Markdown that shows it exactly. A web address becomes an autolink (&lt;…&gt;), which
    /// works on its own and as a link's target ([words]({{SiteUrl}})). Anything else has its
    /// punctuation escaped; its own line breaks and blank lines stay, as breaks and paragraphs.
    /// </summary>
    private static string Literal(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            && !value.Any(c => char.IsWhiteSpace(c) || c is '<' or '>'))
        {
            return $"<{value}>";
        }

        var lines = value.ReplaceLineEndings("\n").Split('\n').Select(line => Punctuation().Replace(line.TrimStart(), @"\$0"));

        return string.Join('\n', lines);
    }

    private static string Html(MarkdownDocument document)
    {
        var body = document.ToHtml(Pipeline).Replace("<a href=", $"<a style=\"{LinkStyle}\" href=", StringComparison.Ordinal);

        return $"<div style=\"font-family:Georgia,serif;font-size:16px;line-height:1.5;color:#1d1d1b\">{body}</div>";
    }

    [GeneratedRegex(@"\{\{\s*([A-Za-z]+)\s*\}\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[!-/:-@\[-`{-~]")]
    private static partial Regex Punctuation();

    /// <summary>The email's plain-text part: the words without the Markdown, and each link's address after it.</summary>
    private static class PlainText
    {
        public static string Write(MarkdownDocument document)
        {
            var text = new StringBuilder();
            Blocks(document, text, prefix: "");

            return text.ToString().Trim();
        }

        private static void Blocks(ContainerBlock container, StringBuilder text, string prefix)
        {
            foreach (var block in container)
            {
                switch (block)
                {
                    case ListBlock list:
                        var number = int.TryParse(list.OrderedStart, out var start) ? start : 1;
                        foreach (var item in list.OfType<ListItemBlock>())
                        {
                            var bullet = list.IsOrdered ? $"{number++}. " : "- ";
                            var items = new StringBuilder();
                            Blocks(item, items, prefix: "");
                            text.Append(prefix).Append(bullet)
                                .Append(items.ToString().Trim().Replace("\n", "\n" + prefix + new string(' ', bullet.Length), StringComparison.Ordinal))
                                .Append('\n');
                        }

                        text.Append('\n');
                        break;

                    case QuoteBlock quote:
                        Blocks(quote, text, prefix + "> ");
                        break;

                    case ContainerBlock other:
                        Blocks(other, text, prefix);
                        break;

                    case CodeBlock code:
                        Lines(code.Lines.ToString(), text, prefix);
                        break;

                    case ThematicBreakBlock:
                        text.Append(prefix).Append("---\n\n");
                        break;

                    case LeafBlock { Inline: { } inline }:
                        var words = new StringBuilder();
                        Inlines(inline, words);
                        Lines(words.ToString(), text, prefix);
                        break;
                }
            }
        }

        private static void Lines(string words, StringBuilder text, string prefix)
        {
            foreach (var line in words.TrimEnd().Split('\n'))
                text.Append(prefix).Append(line).Append('\n');

            text.Append('\n');
        }

        private static void Inlines(ContainerInline container, StringBuilder text)
        {
            foreach (var inline in container)
            {
                switch (inline)
                {
                    case LiteralInline literal:
                        text.Append(literal.Content.ToString());
                        break;

                    case CodeInline code:
                        text.Append(code.Content);
                        break;

                    case LineBreakInline:
                        text.Append('\n');
                        break;

                    case HtmlEntityInline entity:
                        text.Append(entity.Transcoded.ToString());
                        break;

                    case AutolinkInline autolink:
                        text.Append(autolink.Url);
                        break;

                    case LinkInline link:
                        var label = new StringBuilder();
                        Inlines(link, label);
                        text.Append(label);
                        if (link.Url is { Length: > 0 } url && label.ToString() != url && !link.IsAutoLink)
                            text.Append(" (").Append(url).Append(')');
                        break;

                    case ContainerInline other:
                        Inlines(other, text);
                        break;
                }
            }
        }
    }
}
