using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Tracking;

internal interface IHubEzTracking
{
    /// <summary>Mã tra HUB-EZ của 1 đơn (đại lý LINEX ở dbo.Orders, hoặc hub cấu hình); null = không đi HUB-EZ / HUB-EZ tắt.</summary>
    string? CodeFor(OrderTrack? legacy, string? serviceName, string? billConnect);

    /// <summary>Hành trình theo mã HUB-EZ; mã không có / HUB-EZ lỗi thì không có trong kết quả (không ném lỗi).</summary>
    Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> hawbNumbers, CancellationToken cancellationToken);
}

internal sealed class HubEzTrackingClient(
    HttpClient http, IOptions<HubEzOptions> options, IMemoryCache cache, ILogger<HubEzTrackingClient> logger) : IHubEzTracking
{
    /// <summary>HUB-EZ không ghi hạn token; giữ tối đa chừng này, gặp unAuthorizedRequest thì đăng nhập lại.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(6);
    private const string TokenKey = "hubez:token";
    /// <summary>
    /// Số mã hỏi HUB-EZ cùng lúc. Mỗi mã 1 request riêng (17/11/2026): trước gửi cả lô 1 request — tra 10 mã HUB-EZ trả 6–8 giây,
    /// lần đầu (kèm đăng nhập) quá timeout thì mọi bill LINEX trong lần tra mất hành trình, tra lại mới đúng.
    /// </summary>
    private const int Parallel = 5;
    /// <summary>Lần đầu nhiều request song song cùng thiếu token → chỉ 1 request đăng nhập.</summary>
    private static readonly SemaphoreSlim TokenLock = new(1, 1);

    private bool Enabled => options.Value.UserName.Trim().Length > 0 && options.Value.Password.Length > 0;

    public string? CodeFor(OrderTrack? legacy, string? serviceName, string? billConnect) =>
        Enabled ? HubEzHubs.Code(legacy, HubEzHubs.SupplierIds(options.Value.SupplierIds), serviceName, billConnect, options.Value.Hubs) : null;

    public async Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> hawbNumbers, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, HubEzTrack>(StringComparer.OrdinalIgnoreCase);
        if (!Enabled) return result;
        var missing = new List<string>();
        foreach (var hawb in hawbNumbers.Select(h => h.Trim()).Where(h => h.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (cache.TryGetValue(TrackKey(hawb), out HubEzTrack? hit) && hit is not null) result[hawb] = hit;
            else if (!cache.TryGetValue(NoneKey(hawb), out _)) missing.Add(hawb);
        }

        if (missing.Count == 0) return result;
        // Mỗi mã 1 request, song song: mã chậm / lỗi không kéo theo mã khác. Lỗi nhanh (mạng chập chờn) thì thử lại mã đó 1 lần;
        // quá giờ thì thôi (18/11/2026 — trước thử lại cả khi quá giờ, HUB-EZ chậm thì người xem chờ 2 × TimeoutSeconds).
        var fetched = new System.Collections.Concurrent.ConcurrentBag<HubEzTrack>();
        await System.Threading.Tasks.Parallel.ForEachAsync(missing,
            new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = cancellationToken },
            async (hawb, ct) =>
            {
                var (tracks, timedOut) = await FetchAsync([hawb], ct);
                if (tracks is null && !timedOut) (tracks, _) = await FetchAsync([hawb], ct);
                if (tracks is null) return;
                // HUB-EZ trả lời nhưng chưa có mã này (bill mới bàn giao…): nhớ 5 phút, không hỏi lại mỗi lần có người mở xem (18/11/2026).
                if (!tracks.Any(t => string.Equals(t.HawbNumber, hawb, StringComparison.OrdinalIgnoreCase)))
                    cache.Set(NoneKey(hawb), true, NoneLifetime);
                foreach (var track in tracks) fetched.Add(track);
            });
        foreach (var track in fetched)
        {
            cache.Set(TrackKey(track.HawbNumber), track, TimeSpan.FromMinutes(options.Value.CacheMinutes));
            result[track.HawbNumber] = track;
        }
        return result;
    }

    /// <summary>
    /// Tracks null = gọi HUB-EZ lỗi (mất mạng, quá giờ, HTTP lỗi) — khác với rỗng = HUB-EZ không có mã.
    /// TimedOut = lỗi do quá <see cref="HubEzOptions.TimeoutSeconds"/> (không thử lại).
    /// </summary>
    private async Task<(IReadOnlyList<HubEzTrack>? Tracks, bool TimedOut)> FetchAsync(string[] hawbs, CancellationToken ct)
    {
        try
        {
            for (var attempt = 1; attempt <= 2; attempt++)
            {
                var token = await TokenAsync(forceNew: attempt > 1, ct);
                if (token is null) return (null, false);
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/services/app/hawb/ApiGetHawbTracking") { Content = JsonContent.Create(hawbs) };
                request.Headers.Authorization = new("Bearer", token);
                using var response = await http.SendAsync(request, ct);
                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                if (HubEzParser.IsUnauthorized(doc) || response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    cache.Remove(TokenKey);
                    continue; // token hết hạn → đăng nhập lại 1 lần
                }
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("HUB-EZ tracking trả HTTP {Status}", (int)response.StatusCode);
                    return (null, false);
                }
                return (HubEzParser.Tracks(doc), false);
            }
            logger.LogWarning("HUB-EZ từ chối token sau khi đăng nhập lại");
            return (null, false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (ct.IsCancellationRequested) throw;
            logger.LogWarning(e, "Không gọi được HUB-EZ tracking cho mã {Hawb}", string.Join(",", hawbs));
            return (null, e is TaskCanceledException);
        }
    }

    private async Task<string?> TokenAsync(bool forceNew, CancellationToken ct)
    {
        if (!forceNew && cache.TryGetValue(TokenKey, out string? cached) && !string.IsNullOrEmpty(cached)) return cached;
        await TokenLock.WaitAsync(ct);
        try
        {
            // Request khác vừa đăng nhập xong trong lúc chờ → dùng luôn token đó.
            if (!forceNew && cache.TryGetValue(TokenKey, out cached) && !string.IsNullOrEmpty(cached)) return cached;
            return await LoginAsync(ct);
        }
        finally
        {
            TokenLock.Release();
        }
    }

    private async Task<string?> LoginAsync(CancellationToken ct)
    {
        var o = options.Value;
        using var response = await http.PostAsJsonAsync("api/account/Authenticate",
            new { UsernameOrEmailAddress = o.UserName.Trim(), o.Password }, ct);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var token = HubEzParser.Token(doc);
        if (token is null)
        {
            logger.LogWarning("Đăng nhập HUB-EZ thất bại (HTTP {Status}) — kiểm tra HubEz:UserName / Password", (int)response.StatusCode);
            return null;
        }
        cache.Set(TokenKey, token, TokenLifetime);
        return token;
    }

    private static string TrackKey(string hawb) => $"hubez:track:{hawb.ToUpperInvariant()}";

    /// <summary>HUB-EZ đã trả lời "không có mã này" — không hỏi lại trong <see cref="NoneLifetime"/>.</summary>
    private static string NoneKey(string hawb) => $"hubez:none:{hawb.ToUpperInvariant()}";

    private static readonly TimeSpan NoneLifetime = TimeSpan.FromMinutes(5);
}
