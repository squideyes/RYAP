using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using RYAP.Core.Email;

namespace RYAP.Web.Components.Pages.Crew;

/// <summary>
/// One email's wording, in Markdown: written on one tab, seen formatted on another, with its
/// placeholders on a third. Switching tabs keeps what's been typed without saving it.
/// </summary>
public partial class Email
{
    private const string SaveAction = "save";
    private const string ResetAction = "reset";
    private const string MarkdownView = "markdown";
    private const string FormattedView = "formatted";
    private const string PlaceholdersView = "placeholders";

    private static readonly (string View, string Label)[] Views =
    [
        (MarkdownView, "Markdown"),
        (FormattedView, "Formatted"),
        (PlaceholdersView, "Placeholders")
    ];

    private static readonly Dictionary<string, string> Sample = new()
    {
        [EmailTemplates.AuthorName] = "Captain Bluebeard",
        [EmailTemplates.AuthorLocation] = "Port Royal, Jamaica",
        [EmailTemplates.Question] = "What be a pirate's favourite letter?",
        [EmailTemplates.Answer] = "Ye'd think it be R, but his first love be the C!",
        [EmailTemplates.SiteUrl] = "https://ryouapirate.com/",
        [EmailTemplates.ApproveUrl] = "https://ryouapirate.com/moderate?t=sample",
        [EmailTemplates.RejectUrl] = "https://ryouapirate.com/moderate?t=sample",
        [EmailTemplates.EditUrl] = "https://ryouapirate.com/crew/jokes/76",
        [EmailTemplates.ConfirmUrl] = "https://ryouapirate.com/confirm?t=sample",
        [EmailTemplates.LinkDays] = "14",
        [EmailTemplates.SenderName] = "Anne Bonny",
        [EmailTemplates.SenderEmail] = "anne.bonny@example.com",
        [EmailTemplates.Message] = "Ahoy! Me joke about the R-V has a typo in it.\n\nFair winds,\nAnne"
    };

    private EmailKind? kind;
    private bool custom;
    private string? message;
    private string tab = MarkdownView;
    private EmailTemplate saved = new("", "");
    private RenderedEmail? preview;

    [Parameter]
    public string Kind { get; set; } = "";

    [CascadingParameter]
    private HttpContext HttpContext { get; set; } = default!;

    [SupplyParameterFromForm(FormName = "email")]
    private EmailForm? Form { get; set; }

    private string Title => kind is { } k ? EmailTemplates.Describe(k) : "No such email";

    private bool Unstowed => Form is not null && (Form.Subject.Trim() != saved.Subject || Form.Body.Trim() != saved.Body);

    protected override async Task OnInitializedAsync()
    {
        kind = Enum.TryParse<EmailKind>(Kind, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            && !int.TryParse(Kind, out _) ? parsed : null;

        Form ??= new();

        if (kind is not { } k)
            return;

        saved = await LoadAsync(k);

        // A first visit starts from the saved wording; a post brings its own.
        if (HttpMethods.IsGet(HttpContext.Request.Method))
        {
            Form.Subject = saved.Subject;
            Form.Body = saved.Body;
        }

        tab = Views.Any(v => v.View == Form.Tab) ? Form.Tab! : MarkdownView;
        Preview();
    }

    private async Task SubmitAsync(EditContext context)
    {
        if (kind is not { } k || Form is null)
            return;

        if (Form.Go is { } go)
        {
            tab = Views.Any(v => v.View == go) ? go : MarkdownView;
            Preview();
            return;
        }

        var cancellationToken = HttpContext.RequestAborted;

        if (Form.Action == ResetAction)
        {
            await Templates.ResetAsync(k, cancellationToken);
            message = "Changes belayed: the ship's own wording be back.";
        }
        else
        {
            if (!await context.ValidateAsync())
                return;

            await Templates.SaveAsync(k, new EmailTemplate(Form.Subject.Trim(), Form.Body.Trim()), cancellationToken);
            message = "Stowed! The next email of this kind uses it.";
        }

        saved = await LoadAsync(k);
        Form.Subject = saved.Subject;
        Form.Body = saved.Body;
        Preview();
    }

    private async Task<EmailTemplate> LoadAsync(EmailKind k)
    {
        var cancellationToken = HttpContext.RequestAborted;

        custom = await Templates.IsCustomAsync(k, cancellationToken);

        return await Templates.GetAsync(k, cancellationToken);
    }

    // What's in the boxes now, saved or not.
    private void Preview() => preview = EmailRenderer.Render(new EmailTemplate(Form?.Subject ?? "", Form?.Body ?? ""), Sample);

    private sealed class EmailForm
    {
        [Required(ErrorMessage = "Every bottle needs a subject."), StringLength(200)]
        public string Subject { get; set; } = "";

        [Required(ErrorMessage = "Say somethin', matey."), StringLength(5000)]
        public string Body { get; set; } = "";

        public string? Action { get; set; }

        public string? Go { get; set; }

        public string? Tab { get; set; }
    }
}
