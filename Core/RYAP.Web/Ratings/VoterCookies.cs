using Microsoft.AspNetCore.DataProtection;

namespace RYAP.Web.Ratings;

/// <summary>
/// A signed random id in a cookie tells one browser's ratings apart from another's. It holds
/// nothing about the visitor. It's handed out when a page is viewed, never by the rating
/// call itself, and it's signed, so a script can't invent a fresh voter for every vote.
/// </summary>
internal sealed class VoterCookies(IDataProtectionProvider dataProtection)
{
    public const string Name = "ryap-voter";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(730);

    private readonly IDataProtector protector = dataProtection.CreateProtector("RYAP.Voter.v1");

    /// <summary>This browser's voter id, or null when it has no valid cookie.</summary>
    public string? Read(HttpContext? context)
    {
        if (context?.Request.Cookies[Name] is not { Length: > 0 } value)
            return null;

        try
        {
            var voterId = protector.Unprotect(value);
            return voterId.Length == 32 && voterId.All(char.IsAsciiHexDigitLower) ? voterId : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Gives the browser a voter cookie unless it already has a good one.</summary>
    public void EnsureIssued(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Read(context) is not null)
            return;

        context.Response.Cookies.Append(Name, protector.Protect(Guid.NewGuid().ToString("N")), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            IsEssential = true
        });
    }
}
