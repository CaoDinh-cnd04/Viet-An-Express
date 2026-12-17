using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Mật khẩu đăng nhập trang dev: PBKDF2-SHA256, dạng "v1$lần lặp$salt$băm" (base64).</summary>
internal static class DevPasswords
{
    private const int Iterations = 120_000;
    public const int MinLength = 8;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"v1${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string? stored, string password)
    {
        var parts = stored?.Split('$');
        if (parts is not { Length: 4 } || parts[0] != "v1" || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out var iterations)) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }

    /// <summary>Mật khẩu tạm quản trị cấp: 12 ký tự, bỏ chữ dễ nhầm (0/O, 1/l/I).</summary>
    public static string Temporary()
    {
        const string chars = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        return string.Create(12, chars, (span, c) => { for (var i = 0; i < span.Length; i++) span[i] = c[RandomNumberGenerator.GetInt32(c.Length)]; });
    }

    /// <summary>Dấu mật khẩu gắn vào phiên — đổi / đặt lại mật khẩu thì mọi phiên cũ hết hiệu lực.</summary>
    public static string Stamp(string? hash) =>
        hash is null ? "" : Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(hash)).AsSpan(0, 8));
}

/// <summary>Phiên trang dev: base64url(JSON {c, e, s}) + "." + HMAC (khóa suy từ OpenApi:SecretKey, tách miền khỏi link nhãn).</summary>
internal static class DevSessionToken
{
    private sealed record Ticket(int C, long E, string S);
    private const string Domain = "openapi-dev-session|";

    public static string Create(OpenApiSecrets secrets, int clientId, string? passwordHash, DateTimeOffset expires)
    {
        var body = B64(JsonSerializer.SerializeToUtf8Bytes(new Ticket(clientId, expires.ToUnixTimeSeconds(), DevPasswords.Stamp(passwordHash))));
        return body + "." + B64(secrets.Mac(Encoding.UTF8.GetBytes(Domain + body)));
    }

    public static (int ClientId, string Stamp)? Read(OpenApiSecrets secrets, string? token, DateTimeOffset now)
    {
        var dot = token?.IndexOf('.') ?? -1;
        if (token is null || dot <= 0 || token.Length > 400) return null;
        try
        {
            var body = token[..dot];
            if (!CryptographicOperations.FixedTimeEquals(secrets.Mac(Encoding.UTF8.GetBytes(Domain + body)), FromB64(token[(dot + 1)..]))) return null;
            var t = JsonSerializer.Deserialize<Ticket>(FromB64(body));
            return t is null || t.E < now.ToUnixTimeSeconds() ? null : (t.C, t.S);
        }
        catch (Exception e) when (e is FormatException or JsonException) { return null; }
    }

    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static byte[] FromB64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
    }
}

/// <summary>Chặn dò mật khẩu theo tài khoản: sai 5 lần / 15 phút → khóa 15 phút (bộ nhớ backend).</summary>
internal sealed class DevLoginGuard(TimeProvider clock)
{
    private sealed record Entry(int Fails, DateTimeOffset First, DateTimeOffset? LockedUntil);
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public DateTimeOffset? LockedUntil(string account) =>
        _entries.TryGetValue(account, out var e) && e.LockedUntil > clock.GetUtcNow() ? e.LockedUntil : null;

    public void Fail(string account)
    {
        var now = clock.GetUtcNow();
        _entries.AddOrUpdate(account, _ => new Entry(1, now, null), (_, e) =>
        {
            var fresh = now - e.First > TimeSpan.FromMinutes(15) ? new Entry(0, now, null) : e;
            var fails = fresh.Fails + 1;
            return fails >= 5 ? new Entry(0, now, now.AddMinutes(15)) : fresh with { Fails = fails };
        });
    }

    public void Success(string account) => _entries.TryRemove(account, out _);
}

/// <summary>
/// Xác thực trang dev: header X-VA-Dev-Token (phiên), X-VA-Env = test | live. Người dùng = tài khoản chính của khách ở môi trường đó
/// (như Open API) nên dùng lại được các use case Open API. Môi trường chưa có khóa đang dùng thì không xác thực được (trừ cửa tài khoản).
/// Scheme riêng — token này không gọi được API portal của khách.
/// </summary>
internal sealed class OpenApiDevAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    OpenApiSecrets secrets, OpenApiDbContext db, TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "OpenApiDev";
    public const string ClientClaim = "dev_client";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = Request.Headers["X-VA-Dev-Token"].ToString();
        if (token.Length == 0) return AuthenticateResult.NoResult();
        if (!secrets.Enabled || DevSessionToken.Read(secrets, token, clock.GetUtcNow()) is not { } ticket)
            return AuthenticateResult.Fail("Phiên không hợp lệ");

        var client = await db.Clients.AsNoTracking().Where(c => c.Id == ticket.ClientId)
            .Select(c => new { c.Id, c.CustomerId, c.Account, c.PortalPasswordHash }).FirstOrDefaultAsync(Context.RequestAborted);
        if (client?.PortalPasswordHash is null || DevPasswords.Stamp(client.PortalPasswordHash) != ticket.Stamp)
            return AuthenticateResult.Fail("Phiên đã hết hiệu lực");

        var isTest = !string.Equals(Request.Headers["X-VA-Env"].ToString(), "live", StringComparison.OrdinalIgnoreCase);
        var principal = OpenApiAuthHandler.Principal(client.Id, client.CustomerId, client.Account, isTest);
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(ClientClaim, client.Id.ToString(CultureInfo.InvariantCulture)));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
}
