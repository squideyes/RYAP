using Microsoft.Extensions.Options;

namespace RYAP.Web.Notifications;

/// <summary>Emails the site's owner about each new joke, one at a time, off the request path.</summary>
internal sealed partial class NewJokeNotifier(
    NewJokeQueue queue,
    IServiceScopeFactory scopes,
    ModerationLinks links,
    IOptions<NotificationOptions> options,
    ILogger<NewJokeNotifier> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (!settings.IsConfigured)
            LogDisabled(logger);

        await foreach (var joke in queue.ReadAllAsync(stoppingToken))
        {
            if (!settings.IsConfigured)
                continue;

            try
            {
                await using var scope = scopes.CreateAsyncScope();

                var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

                if (await sender.SendAsync(NewJokeEmail.Create(joke, settings, links), stoppingToken))
                    LogSent(logger, joke.Id);
            }
#pragma warning disable CA1031 // One failed email mustn't stop the ones after it.
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(logger, ex, joke.Id);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "New-joke emails are off: set Notifications:To, From, ResendApiKey and SiteUrl to turn them on")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Emailed the moderator about joke {JokeId}")]
    private static partial void LogSent(ILogger logger, int jokeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't email the moderator about joke {JokeId}")]
    private static partial void LogFailed(ILogger logger, Exception exception, int jokeId);
}
