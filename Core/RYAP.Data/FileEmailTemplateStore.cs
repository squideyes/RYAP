using System.Text;
using RYAP.Core.Email;

namespace RYAP.Data;

/// <summary>
/// Keeps the crew's wording of each email as a text file in a folder beside the database
/// (so it rides along with backups, and can be read or fixed by hand): a <c>Subject:</c>
/// line, a blank line, then the body. No file means the default wording.
/// </summary>
public sealed class FileEmailTemplateStore(string directory) : IEmailTemplateStore
{
    private const string SubjectPrefix = "Subject:";

    public async Task<EmailTemplate> GetAsync(EmailKind kind, CancellationToken cancellationToken)
    {
        var path = PathOf(kind);

        if (!File.Exists(path))
            return EmailTemplates.Default(kind);

        var content = (await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false)).ReplaceLineEndings("\n");
        var newline = content.IndexOf('\n', StringComparison.Ordinal);
        var first = newline < 0 ? content : content[..newline];

        return first.StartsWith(SubjectPrefix, StringComparison.OrdinalIgnoreCase)
            ? new EmailTemplate(first[SubjectPrefix.Length..].Trim(), newline < 0 ? "" : content[(newline + 1)..].Trim('\n'))
            : EmailTemplates.Default(kind);
    }

    public Task<bool> IsCustomAsync(EmailKind kind, CancellationToken cancellationToken) =>
        Task.FromResult(File.Exists(PathOf(kind)));

    public async Task SaveAsync(EmailKind kind, EmailTemplate wording, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(wording);

        Directory.CreateDirectory(directory);

        var content = $"{SubjectPrefix} {wording.Subject.ReplaceLineEndings(" ").Trim()}\n\n{wording.Body.ReplaceLineEndings("\n").Trim()}\n";
        var path = PathOf(kind);
        var temporary = path + ".tmp";

        // Written aside, then swapped in, so a crash mid-write never leaves half an email.
        await File.WriteAllTextAsync(temporary, content, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        File.Move(temporary, path, overwrite: true);
    }

    public Task ResetAsync(EmailKind kind, CancellationToken cancellationToken)
    {
        File.Delete(PathOf(kind));
        return Task.CompletedTask;
    }

    private string PathOf(EmailKind kind) => Path.Combine(directory, $"{kind.ToString().ToLowerInvariant()}.txt");
}
