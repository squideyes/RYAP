namespace RYAP.Web.Notifications;

internal sealed record EmailMessage(
    string From,
    string To,
    string Subject,
    string Html,
    string Text,
    string IdempotencyKey,
    string? ReplyTo = null);
