using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Thông tin 1 khóa đang hoạt động, đã giải mã secret — đệm 1 phút để mỗi request không phải đọc database.</summary>
internal sealed record OpenApiKey(
    int ClientId, int CustomerId, string Account, bool IsTest, byte Status, bool IssueBill, int RatePerMinute,
    int CredentialId, string Secret, IReadOnlyList<string> Ips);

/// <summary>Đọc khóa theo apiAccount (đệm bộ nhớ). Cấp / thu hồi khóa, đổi IP, khóa khách thì gọi <see cref="Invalidate"/>.</summary>
internal sealed class OpenApiClientStore(OpenApiDbContext db, OpenApiSecrets secrets, IMemoryCache cache)
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);

    public async Task<OpenApiKey?> FindAsync(string account, bool isTest, CancellationToken ct)
    {
        var key = CacheKey(account, isTest);
        if (cache.TryGetValue(key, out OpenApiKey? hit)) return hit;

        var row = await db.Clients.AsNoTracking()
            .Where(c => c.Account == account)
            .Select(c => new
            {
                c.Id, c.CustomerId, c.Account, c.Status, c.IssueBill, c.RatePerMinute,
                Credential = c.Credentials.Where(k => k.Status == ApiCredential.Active && k.IsTest == isTest)
                    .Select(k => new { k.Id, k.SecretCipher }).FirstOrDefault(),
                Ips = c.Ips.Select(i => i.Cidr).ToList()
            })
            .FirstOrDefaultAsync(ct);
        OpenApiKey? found = row?.Credential is null ? null : new OpenApiKey(
            row.Id, row.CustomerId, row.Account, isTest, row.Status, row.IssueBill, row.RatePerMinute,
            row.Credential.Id, secrets.Decrypt(row.Credential.SecretCipher), row.Ips);
        cache.Set(key, found, CacheFor);
        return found;
    }

    public void Invalidate(string account)
    {
        cache.Remove(CacheKey(account, false));
        cache.Remove(CacheKey(account, true));
    }

    private static string CacheKey(string account, bool isTest) => $"openapi:key:{account.ToUpperInvariant()}:{isTest}";
}

/// <summary>Chống dùng lại nonce (10 phút) và giới hạn tần suất theo khóa (cửa sổ 1 phút) — bộ nhớ backend, không lưu database.</summary>
internal sealed class OpenApiRequestGuard(TimeProvider clock)
{
    private static readonly TimeSpan NonceWindow = TimeSpan.FromMinutes(10);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _nonces = new();
    private readonly ConcurrentDictionary<string, Window> _windows = new();
    private readonly ConcurrentDictionary<int, DateTimeOffset> _lastUsedWritten = new();
    private DateTimeOffset _nextSweep;

    private sealed class Window
    {
        public DateTimeOffset Start;
        public int Count;
    }

    /// <summary>true = nonce mới (đã ghi nhận); false = đã dùng trong 10 phút.</summary>
    public bool TryUseNonce(string account, string nonce)
    {
        var now = clock.GetUtcNow();
        Sweep(now);
        return _nonces.TryAdd($"{account}\n{nonce}", now + NonceWindow);
    }

    /// <summary>null = được phép; số giây phải đợi nếu vượt <paramref name="perMinute"/> trong cửa sổ hiện tại.</summary>
    public int? TryAcquire(string partition, int perMinute)
    {
        var now = clock.GetUtcNow();
        var window = _windows.GetOrAdd(partition, _ => new Window { Start = now });
        lock (window)
        {
            if (now - window.Start >= TimeSpan.FromMinutes(1)) { window.Start = now; window.Count = 0; }
            if (window.Count >= perMinute) return Math.Max(1, (int)Math.Ceiling((window.Start.AddMinutes(1) - now).TotalSeconds));
            window.Count++;
            return null;
        }
    }

    /// <summary>Ghi LastUsedAt tối đa 5 phút / lần / khóa (tránh UPDATE mỗi request).</summary>
    public bool ShouldWriteLastUsed(int credentialId)
    {
        var now = clock.GetUtcNow();
        if (_lastUsedWritten.TryGetValue(credentialId, out var last) && now - last < TimeSpan.FromMinutes(5)) return false;
        _lastUsedWritten[credentialId] = now;
        return true;
    }

    private void Sweep(DateTimeOffset now)
    {
        if (now < _nextSweep) return;
        _nextSweep = now.AddMinutes(1);
        foreach (var (key, expires) in _nonces)
            if (expires <= now) _nonces.TryRemove(key, out _);
        foreach (var (key, window) in _windows)
            if (now - window.Start > TimeSpan.FromMinutes(2)) _windows.TryRemove(key, out _);
    }
}
