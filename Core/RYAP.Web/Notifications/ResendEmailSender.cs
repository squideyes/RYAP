using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace RYAP.Web.Notifications;

/// <summary>
/// Sends through Resend's HTTP API. DigitalOcean blocks outgoing SMTP from droplets, so
/// email has to go over HTTPS.
/// </summary>
internal sealed partial class ResendEmailSender(
    HttpClient http,
    IOptions<NotificationOptions> options,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    public static readonly Uri BaseAddress = new("https://api.resend.com/");

    public async Task<bool> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new ResendEmail(
                message.From, [message.To], message.Subject, message.Html, message.Text, message.ReplyTo))
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ResendApiKey);

        // Retries by the resilience handler then can't send the same email twice.
        request.Headers.Add("Idempotency-Key", message.IdempotencyKey);

        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
            return true;

        LogRefused(logger, (int)response.StatusCode,
            await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));

        return false;
    }

    private sealed record ResendEmail(
        string From, string[] To, string Subject, string Html, string Text,
        [property: JsonPropertyName("reply_to"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ReplyTo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Resend refused an email with status {StatusCode}: {Body}")]
    private static partial void LogRefused(ILogger logger, int statusCode, string body);
}
