using System.Globalization;

namespace RYAP.UnitTests;

/// <summary>Voter ids as the ryap-voter cookie holds them (32 lowercase hex digits).</summary>
internal static class Voters
{
    public const string First = "0123456789abcdef0123456789abcdef";
    public const string Second = "fedcba9876543210fedcba9876543210";

    /// <summary>Networks as <c>NetworkFingerprint</c> names them.</summary>
    public const string HomeNetwork = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    public static string Numbered(int n) => n.ToString("x32", CultureInfo.InvariantCulture);
}
