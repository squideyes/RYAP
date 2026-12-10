using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace RYAP.Web;

/// <summary>
/// Which proxies may tell the app who the visitor really is. Behind the droplet's proxy every
/// request arrives from the proxy's address; the proxy names the visitor in X-Forwarded-For and
/// the scheme in X-Forwarded-Proto. Those headers are believed only from the addresses listed
/// here (plus loopback), so anyone else who sends them is still seen as themselves.
/// </summary>
internal static class TrustedProxies
{
    public const string Section = "ForwardedHeaders";

    public static void Configure(ForwardedHeadersOptions options, IConfiguration settings)
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        foreach (var network in Entries(settings, "KnownNetworks"))
        {
            options.KnownIPNetworks.Add(System.Net.IPNetwork.TryParse(network, out var parsed)
                ? parsed
                : throw Invalid("KnownNetworks", network));
        }

        foreach (var proxy in Entries(settings, "KnownProxies"))
        {
            options.KnownProxies.Add(IPAddress.TryParse(proxy, out var parsed)
                ? parsed
                : throw Invalid("KnownProxies", proxy));
        }
    }

    private static IEnumerable<string> Entries(IConfiguration settings, string key) =>
        (settings.GetSection(key).Get<string[]>() ?? []).Where(entry => !string.IsNullOrWhiteSpace(entry));

    private static InvalidOperationException Invalid(string key, string entry) =>
        new($"{Section}:{key} has an entry that isn't an address or network: '{entry}'.");
}
