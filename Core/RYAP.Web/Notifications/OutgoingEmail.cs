using RYAP.Core.Email;

namespace RYAP.Web.Notifications;

/// <summary>
/// An email waiting to go: which template, to whom, and the values for its placeholders.
/// It's worded when sent, so the crew's latest wording is the one used.
/// </summary>
internal sealed record OutgoingEmail(
    EmailKind Kind,
    string To,
    IReadOnlyDictionary<string, string> Values,
    string IdempotencyKey,
    string? ReplyTo = null);
