using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace RYAP.Web.Ratings;

/// <summary>
/// Which network a visitor is on, as a keyed hash: the same for everyone behind one home or
/// office address, useless to anyone without the key, and never the address itself. IPv6
/// addresses are cut to their /64, since one household gets a whole /64 to roam in.
/// </summary>
internal sealed class NetworkFingerprint(byte[] key)
{
    /// <summary>Uses the key in this file, making one the first time.</summary>
    public static NetworkFingerprint FromKeyFile(string keyFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyFile);

        if (File.Exists(keyFile))
            return new NetworkFingerprint(File.ReadAllBytes(keyFile));

        var key = RandomNumberGenerator.GetBytes(32);
        Directory.CreateDirectory(Path.GetDirectoryName(keyFile)!);
        File.WriteAllBytes(keyFile, key);

        return new NetworkFingerprint(key);
    }

    public string? Of(IPAddress? address)
    {
        if (address is null)
            return null;

        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        var bytes = address.GetAddressBytes();

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            bytes = bytes[..8];

        return Convert.ToHexStringLower(HMACSHA256.HashData(key, bytes))[..32];
    }
}
