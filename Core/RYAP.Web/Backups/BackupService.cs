using Microsoft.Extensions.Options;

namespace RYAP.Web.Backups;

/// <summary>Runs <see cref="DatabaseBackup"/> once a day, at <see cref="BackupOptions.TimeOfDayUtc"/>.</summary>
internal sealed partial class BackupService(
    IServiceProvider services,
    IOptions<BackupOptions> options,
    TimeProvider clock,
    ILogger<BackupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            LogOff(logger);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = clock.GetUtcNow();
            await Task.Delay(UntilNext(now, options.Value.TimeOfDayUtc), clock, stoppingToken);

            try
            {
                await services.GetRequiredService<DatabaseBackup>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Tomorrow's run tries again; the site carries on either way.
                LogFailed(logger, ex);
            }
        }
    }

    /// <summary>How long until the next <paramref name="timeOfDayUtc"/>, today's if it's still ahead.</summary>
    public static TimeSpan UntilNext(DateTimeOffset now, TimeOnly timeOfDayUtc)
    {
        var utc = now.UtcDateTime;
        var next = utc.Date + timeOfDayUtc.ToTimeSpan();

        if (next <= utc)
            next = next.AddDays(1);

        return next - utc;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Backups are off: set Backups:ServiceUrl, Bucket, AccessKey and SecretKey to turn them on")]
    private static partial void LogOff(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "The nightly backup failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
