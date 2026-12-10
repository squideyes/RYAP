namespace RYAP.Core.Email;

/// <summary>Where the crew's own wording of each email is kept.</summary>
public interface IEmailTemplateStore
{
    /// <summary>The crew's wording, or the default when they haven't changed it.</summary>
    Task<EmailTemplate> GetAsync(EmailKind kind, CancellationToken cancellationToken);

    Task<bool> IsCustomAsync(EmailKind kind, CancellationToken cancellationToken);

    Task SaveAsync(EmailKind kind, EmailTemplate wording, CancellationToken cancellationToken);

    /// <summary>Goes back to the default wording.</summary>
    Task ResetAsync(EmailKind kind, CancellationToken cancellationToken);
}
