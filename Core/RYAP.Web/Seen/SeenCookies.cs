using RYAP.Core;

namespace RYAP.Web.Seen;

/// <summary>
/// The <c>ryap-seen</c> cookie: which jokes this browser has been shown, so the next visit
/// starts with ones it hasn't. It holds joke ids and nothing about the visitor; a forged one
/// only reorders the forger's own deck, so it isn't signed.
/// </summary>
internal static class SeenCookies
{
    public const string Name = "ryap-seen";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    /// <summary>The jokes this browser has seen; empty without a cookie.</summary>
    public static HashSet<int> Read(HttpContext? context) => SeenJokes.Decode(context?.Request.Cookies[Name]);

    /// <summary>Adds a joke to this browser's seen jokes.</summary>
    public static void Add(HttpContext context, int jokeId)
    {
        ArgumentNullException.ThrowIfNull(context);

        var seen = Read(context);

        if (!SeenJokes.IsRemembered(jokeId) || !seen.Add(jokeId))
            return;

        context.Response.Cookies.Append(Name, SeenJokes.Encode(seen), new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            IsEssential = true
        });
    }
}
