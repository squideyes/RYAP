namespace RYAP.Web.Ratings;

/// <summary>
/// A random id in a cookie tells one browser's ratings apart from another's. It holds
/// nothing about the visitor and is only set once they rate something.
/// </summary>
internal static class VoterCookie
{
    public const string Name = "ryap-voter";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(730);

    public static string? Read(HttpContext? context) =>
        context?.Request.Cookies[Name] is { } value && IsWellFormed(value) ? value : null;

    public static string ReadOrIssue(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Read(context) is { } existing)
            return existing;

        var voterId = Guid.NewGuid().ToString("N");

        context.Response.Cookies.Append(Name, voterId, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            IsEssential = true
        });

        return voterId;
    }

    private static bool IsWellFormed(string value) =>
        value.Length == 32 && value.All(char.IsAsciiHexDigitLower);
}
