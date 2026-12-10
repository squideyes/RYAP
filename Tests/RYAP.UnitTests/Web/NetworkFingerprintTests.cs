using System.Net;
using RYAP.Web.Ratings;

namespace RYAP.UnitTests.Web;

public sealed class NetworkFingerprintTests
{
    private readonly NetworkFingerprint networks = new(new byte[32]);

    [Fact]
    public void Of_NeverHoldsTheAddress()
    {
        var fingerprint = networks.Of(IPAddress.Parse("203.0.113.7"));

        fingerprint.ShouldNotBeNull().Length.ShouldBe(32);
        fingerprint.ShouldNotContain("203");
    }

    [Fact]
    public void Of_GivesOneIpv6HouseholdOneNetwork()
    {
        networks.Of(IPAddress.Parse("2001:db8:1:2::1"))
            .ShouldBe(networks.Of(IPAddress.Parse("2001:db8:1:2:ffff:ffff:ffff:ffff")));
        networks.Of(IPAddress.Parse("2001:db8:1:2::1"))
            .ShouldNotBe(networks.Of(IPAddress.Parse("2001:db8:1:3::1")));
    }

    [Fact]
    public void Of_TreatsAMappedIpv4AddressAsItself()
    {
        networks.Of(IPAddress.Parse("::ffff:203.0.113.7")).ShouldBe(networks.Of(IPAddress.Parse("203.0.113.7")));
    }

    [Fact]
    public void Of_DependsOnTheKey()
    {
        var address = IPAddress.Parse("203.0.113.7");

        new NetworkFingerprint([.. Enumerable.Repeat((byte)1, 32)]).Of(address).ShouldNotBe(networks.Of(address));
    }

    [Fact]
    public void FromKeyFile_KeepsTheSameKeyAcrossRestarts()
    {
        var keyFile = Path.Combine(Path.GetTempPath(), "ryap-tests", Guid.NewGuid().ToString("N"), "network.key");
        var address = IPAddress.Parse("203.0.113.7");

        try
        {
            NetworkFingerprint.FromKeyFile(keyFile).Of(address)
                .ShouldBe(NetworkFingerprint.FromKeyFile(keyFile).Of(address));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(keyFile)!, recursive: true);
        }
    }
}
