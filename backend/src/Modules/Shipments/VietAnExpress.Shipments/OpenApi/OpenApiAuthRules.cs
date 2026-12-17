using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Hàm thuần của xác thực Open API (web/docs/OPEN_API.md mục 4) — có test.</summary>
internal static class OpenApiAuthRules
{
    public const string TestSuffix = "-TEST";
    public static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    /// <summary>"{timestamp}\n{nonce}\n{METHOD}\n{PATH kèm query}\n{BODY}".</summary>
    public static string StringToSign(string timestamp, string nonce, string method, string pathAndQuery, string body) =>
        string.Join('\n', timestamp, nonce, method.ToUpperInvariant(), pathAndQuery, body);

    /// <summary>HMAC-SHA256 hex chữ thường.</summary>
    public static string Sign(string secret, string stringToSign) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(stringToSign)));

    /// <summary>So chữ ký không lộ thời gian (chống dò từng ký tự); không phân biệt hoa thường của hex.</summary>
    public static bool SignatureMatches(string expectedHex, string? given) =>
        given is { Length: 64 } && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex), Encoding.ASCII.GetBytes(given.ToLowerInvariant()));

    /// <summary>Timestamp mili giây Unix, lệch giờ máy chủ tối đa 5 phút.</summary>
    public static bool TimestampFresh(string? timestamp, DateTimeOffset now) =>
        long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
        && ms is > 0 and < 253402300799999
        && (DateTimeOffset.FromUnixTimeMilliseconds(ms) - now).Duration() <= MaxClockSkew;

    /// <summary>Nonce 16–64 ký tự in được, không khoảng trắng.</summary>
    public static bool NonceValid(string? nonce) =>
        nonce is { Length: >= 16 and <= 64 } && nonce.All(c => c is > ' ' and < '\u007f');

    /// <summary>"VA201008-TEST" → ("VA201008", true); "VA201008" → ("VA201008", false).</summary>
    public static (string Account, bool IsTest) SplitAccount(string account) =>
        account.EndsWith(TestSuffix, StringComparison.OrdinalIgnoreCase)
            ? (account[..^TestSuffix.Length], true)
            : (account, false);

    public static string AccountOf(int customerId) => "VA" + customerId.ToString(CultureInfo.InvariantCulture);

    /// <summary>Danh sách IP trống = mọi IP. Mỗi dòng: IP đơn ("203.0.113.10") hoặc CIDR ("203.0.113.0/24", IPv6 được).</summary>
    public static bool IpAllowed(IReadOnlyCollection<string> cidrs, IPAddress? ip)
    {
        if (cidrs.Count == 0) return true;
        if (ip is null) return false;
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return cidrs.Any(c => CidrContains(c, ip));
    }

    public static bool CidrValid(string cidr) => TryParseCidr(cidr, out _, out _);

    private static bool CidrContains(string cidr, IPAddress ip) =>
        TryParseCidr(cidr, out var network, out var prefix)
        && network.AddressFamily == ip.AddressFamily
        && PrefixEquals(network.GetAddressBytes(), ip.GetAddressBytes(), prefix);

    private static bool TryParseCidr(string cidr, out IPAddress network, out int prefix)
    {
        network = IPAddress.None;
        prefix = 0;
        var parts = cidr.Trim().Split('/');
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var addr)) return false;
        network = addr;
        var max = addr.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        if (parts.Length == 1) { prefix = max; return true; }
        return int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out prefix) && prefix <= max;
    }

    private static bool PrefixEquals(byte[] a, byte[] b, int bits)
    {
        var full = bits / 8;
        for (var i = 0; i < full; i++) if (a[i] != b[i]) return false;
        var rest = bits % 8;
        if (rest == 0) return true;
        var mask = (byte)(0xFF << (8 - rest));
        return (a[full] & mask) == (b[full] & mask);
    }
}
