using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace RYAP.Web.Tellers;

/// <summary>Which teller, at which address, a confirm link is for.</summary>
internal sealed record AddressToConfirm(int AuthorId, string Email);

/// <summary>
/// Signed, expiring links that confirm a teller's email address. Like the moderation links,
/// they open a page with a button rather than acting straight away, so an email scanner that
/// follows links can't confirm an address for someone.
/// </summary>
internal sealed class ConfirmationLinks(IDataProtectionProvider dataProtection, TimeProvider clock)
{
    public const string Path = "confirm";
    public const string TokenParameter = "t";

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);

    private readonly ITimeLimitedDataProtector protector =
        dataProtection.CreateProtector("RYAP.ConfirmEmail.v1").ToTimeLimitedDataProtector();

    public string CreateToken(AddressToConfirm address)
    {
        ArgumentNullException.ThrowIfNull(address);

        var payload = string.Create(CultureInfo.InvariantCulture, $"{address.AuthorId}:{address.Email}");

        return protector.Protect(payload, clock.GetUtcNow() + Lifetime);
    }

    public Uri CreateUrl(Uri siteUrl, AddressToConfirm address) =>
        new(siteUrl, $"{Path}?{TokenParameter}={Uri.EscapeDataString(CreateToken(address))}");

    /// <summary>The address a token stands for, or null when it's forged, mangled or expired.</summary>
    public AddressToConfirm? Read(string? token)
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

        var colon = payload.IndexOf(':', StringComparison.Ordinal);

        return colon > 0
            && int.TryParse(payload.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var authorId)
            && payload[(colon + 1)..] is { Length: > 0 } email
            ? new AddressToConfirm(authorId, email)
            : null;
    }
}
