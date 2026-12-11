using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using RYAP.Core;

namespace RYAP.Web.Tellers;

/// <summary>
/// Remembers who sent the last joke from a browser (email, name and home port) so the next
/// one starts filled in. The cookie is encrypted and kept from scripts, so nothing but this
/// site can read the address in it.
/// </summary>
internal sealed class TellerCookies(IDataProtectionProvider dataProtection)
{
    public const string Name = "ryap-teller";

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    private readonly IDataProtector protector = dataProtection.CreateProtector("RYAP.Teller.v1");

    /// <summary>Who this browser last sent a joke as, or null when it has no good cookie.</summary>
    public Teller? Read(HttpContext? context)
    {
        if (context?.Request.Cookies[Name] is not { Length: > 0 } value)
            return null;

        try
        {
            return JsonSerializer.Deserialize<Teller>(protector.Unprotect(value)) is { } teller
                && teller.Email is { Length: > 0 } && teller.Name is not null && teller.Location is not null
                ? teller
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public void Remember(HttpContext context, Teller teller)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(teller);

        if (context.Response.HasStarted)
            return;

        context.Response.Cookies.Append(Name, protector.Protect(JsonSerializer.Serialize(teller)), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            IsEssential = true
        });
    }

    public static void Forget(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.Response.HasStarted)
            context.Response.Cookies.Delete(Name, new CookieOptions { Secure = context.Request.IsHttps, SameSite = SameSiteMode.Lax });
    }
}
