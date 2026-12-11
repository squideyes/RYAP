using System.Text.RegularExpressions;

namespace RYAP.IntegrationTests;

/// <summary>Posts a page's form the way a browser would: its handler name, antiforgery token and fields.</summary>
internal static partial class Forms
{
    public static async Task<HttpResponseMessage> SubmitAsync(
        this HttpClient client, string url, string page, string handler,
        IEnumerable<KeyValuePair<string, string>> fields, CancellationToken cancellationToken)
    {
        using var form = new FormUrlEncodedContent(
        [
            new("_handler", handler),
            new("__RequestVerificationToken", AntiforgeryToken().Match(page).Groups[1].Value),
            .. fields
        ]);

        return await client.PostAsync(url, form, cancellationToken);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
