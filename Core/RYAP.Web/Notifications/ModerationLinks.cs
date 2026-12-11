using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace RYAP.Web.Notifications;

internal enum ModerationAction
{
    Approve,
    Reject
}

internal sealed record ModerationRequest(int JokeId, ModerationAction Action);

/// <summary>
/// Signed, expiring links that approve or reject one joke. They open a confirm page rather
/// than acting straight away, so an email scanner that follows links can't approve anything.
/// </summary>
internal sealed class ModerationLinks(IDataProtectionProvider dataProtection, TimeProvider clock)
{
    public const string Path = "moderate";
    public const string TokenParameter = "t";

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    private readonly ITimeLimitedDataProtector protector =
        dataProtection.CreateProtector("RYAP.Moderation.v1").ToTimeLimitedDataProtector();

    public string CreateToken(ModerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var payload = string.Create(CultureInfo.InvariantCulture, $"{request.Action}:{request.JokeId}");

        return protector.Protect(payload, clock.GetUtcNow() + Lifetime);
    }

    public Uri CreateUrl(Uri siteUrl, ModerationRequest request) =>
        new(siteUrl, $"{Path}?{TokenParameter}={Uri.EscapeDataString(CreateToken(request))}");

    /// <summary>The request a token stands for, or null when it's forged, mangled or expired.</summary>
    public ModerationRequest? Read(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        string payload;

        try
        {
            payload = protector.Unprotect(token, out _);
        }
        catch (CryptographicException)
        {
            return null;
        }

        var parts = payload.Split(':');

        return parts.Length == 2
            && Enum.TryParse<ModerationAction>(parts[0], out var action)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var jokeId)
            ? new ModerationRequest(jokeId, action)
            : null;
    }
}
