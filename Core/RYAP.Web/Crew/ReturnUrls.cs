namespace RYAP.Web.Crew;

/// <summary>Where to go after signing in: only a path on this site, so sign-in can't bounce anyone elsewhere.</summary>
internal static class ReturnUrls
{
    public const string Default = "/crew";

    public static string Safe(string? returnUrl) =>
        returnUrl is { Length: > 1 } url
        && url[0] == '/'
        && url[1] != '/'
        && url[1] != '\\'
        && Uri.IsWellFormedUriString(url, UriKind.Relative)
            ? url
            : Default;
}
