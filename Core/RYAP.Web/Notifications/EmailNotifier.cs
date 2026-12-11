using Microsoft.Extensions.Options;
using RYAP.Core.Email;

namespace RYAP.Web.Notifications;

/// <summary>Words and sends queued emails one at a time, off the request path.</summary>
internal sealed partial class EmailNotifier(
    EmailQueue queue,
    IServiceScopeFactory scopes,
    IEmailTemplateStore templates,
    IOptions<NotificationOptions> options,
    ILogger<EmailNotifier> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.IsConfigured)
            LogDisabled(logger);

        await foreach (var email in queue.ReadAllAsync(stoppingToken))
        {
            if (!settings.IsConfigured)
                continue;

            try
            {
                var wording = await templates.GetAsync(email.Kind, stoppingToken);
                var rendered = EmailRenderer.Render(wording, email.Values);

                await using var scope = scopes.CreateAsyncScope();

                var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
                var message = new EmailMessage(
                    settings.From!, email.To, rendered.Subject, rendered.Html, rendered.Text, email.IdempotencyKey, email.ReplyTo);

                if (await sender.SendAsync(message, stoppingToken))
                    LogSent(logger, email.Kind);
            }
#pragma warning disable CA1031 // One failed email mustn't stop the ones after it.
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex, email.Kind);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Emails are off: set Notifications:From and SiteUrl, plus ResendApiKey (or a mailpit connection string) to turn them on")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent a {Kind} email")]
    private static partial void LogSent(ILogger logger, EmailKind kind);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't send a {Kind} email")]
    private static partial void LogFailed(ILogger logger, Exception exception, EmailKind kind);
}
