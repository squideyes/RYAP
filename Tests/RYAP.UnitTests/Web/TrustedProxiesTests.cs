using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using RYAP.Web;

namespace RYAP.UnitTests.Web;

public sealed class TrustedProxiesTests
{
    private const string DockerNetworks = "172.16.0.0/12";
    private const string ProxyAddress = "10.0.0.5";

    [Fact]
    public void Configure_ReadsTheVisitorAndSchemeFromTheProxy()
    {
        var options = Configured([]);

        options.ForwardedHeaders.ShouldBe(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
    }

    [Fact]
    public void Configure_TrustsOnlyLoopbackWhenNothingIsListed()
    {
        var options = Configured([]);

        options.KnownIPNetworks.ShouldBe([System.Net.IPNetwork.Parse("127.0.0.0/8")]);
        options.KnownProxies.ShouldBe([IPAddress.IPv6Loopback]);
    }

    [Fact]
    public void Configure_AddsTheListedNetworksAndProxies()
    {
        var options = Configured(new()
        {
            ["KnownNetworks:0"] = DockerNetworks,
            ["KnownProxies:0"] = ProxyAddress
        });

        options.KnownIPNetworks.ShouldContain(System.Net.IPNetwork.Parse(DockerNetworks));
        options.KnownProxies.ShouldContain(IPAddress.Parse(ProxyAddress));
    }

    [Fact]
    public void Configure_IgnoresBlankEntries()
    {
        var options = Configured(new() { ["KnownNetworks:0"] = " " });

        options.KnownIPNetworks.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("KnownNetworks:0", "172.16.0.0/40")]
    [InlineData("KnownNetworks:0", "the docker network")]
    [InlineData("KnownProxies:0", "proxy.local")]
    public void Configure_RefusesAnEntryThatIsNotAnAddress(string key, string entry)
    {
        var refusal = Should.Throw<InvalidOperationException>(() => Configured(new() { [key] = entry }));

        refusal.Message.ShouldContain(entry);
    }

    private static ForwardedHeadersOptions Configured(Dictionary<string, string?> settings)
    {
        var options = new ForwardedHeadersOptions();
        TrustedProxies.Configure(options, new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return options;
    }
}
