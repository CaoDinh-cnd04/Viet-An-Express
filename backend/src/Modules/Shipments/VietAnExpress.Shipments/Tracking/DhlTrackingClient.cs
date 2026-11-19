using System.Net;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Application;

namespace VietAnExpress.Shipments.Tracking;

internal interface IDhlTracking
{
    /// <summary>Bật khi đã cấu hình ít nhất 1 key.</summary>
    bool Enabled { get; }

    /// <summary>Hành trình DHL theo mã (Orders.ConnectAWB); mã DHL không có / DHL lỗi / hết lượt trong ngày thì không có trong kết quả (không ném lỗi).</summary>
    Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);
}

/// <summary>Gọi DHL Shipment Tracking - Unified API: GET /track/shipments?trackingNumber=… với header DHL-API-Key.</summary>
internal sealed class DhlTrackingClient(
    HttpClient http, IOptions<DhlOptions> options, IMemoryCache cache, TimeProvider clock, ILogger<DhlTrackingClient> logger) : IDhlTracking
{
    /// <summary>Số mã hỏi DHL cùng lúc (trang tra cứu tối đa 10 mã) — ít để không bị DHL chặn vì gọi dồn.</summary>
    private const int Parallel = 3;

    // Đếm lượt gọi trong ngày (chung mọi request của tiến trình) và key đang dùng.
    private static readonly Lock CountLock = new();
    private static DateOnly countDay;
    private static int countToday;
    private static int keyIndex;

    private string[] Keys => options.Value.ApiKeys.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool Enabled => Keys.Length > 0;

    public async Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        var result = new System.Collections.Concurrent.ConcurrentDictionary<string, HubEzTrack>(StringComparer.OrdinalIgnoreCase);
        if (!Enabled) return result;
        var missing = new List<string>();
        foreach (var code in codes.Select(c => c.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (cache.TryGetValue(CacheKey(code), out HubEzTrack? hit)) { if (hit is not null) result[code] = hit; }
            else missing.Add(code);
        }

        await System.Threading.Tasks.Parallel.ForEachAsync(missing,
            new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = cancellationToken },
            async (code, ct) =>
            {
                var (track, answered) = await FetchAsync(code, ct);
                // DHL đã trả lời (có / không có mã) → nhớ; lỗi / hết lượt thì không nhớ để lần sau hỏi lại.
                if (answered) cache.Set(CacheKey(code), track, TimeSpan.FromMinutes(options.Value.CacheMinutes));
                if (track is not null) result[code] = track;
            });
        return result;
    }

    /// <summary>Answered = DHL trả lời được (200 hoặc 404 không có mã); key hết lượt (429 / 401 / 403) thì thử key sau, mỗi key 1 lần.</summary>
    private async Task<(HubEzTrack? Track, bool Answered)> FetchAsync(string code, CancellationToken ct)
    {
        var keys = Keys;
        for (var attempt = 0; attempt < keys.Length; attempt++)
        {
            if (!TakeQuota()) return (null, false);
            var index = Interlocked.Increment(ref keyIndex);
            var key = keys[(int)((uint)index % (uint)keys.Length)];
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"track/shipments?trackingNumber={Uri.EscapeDataString(code)}");
                request.Headers.Add("DHL-API-Key", key);
                using var response = await http.SendAsync(request, ct);
                if (response.StatusCode == HttpStatusCode.NotFound) return (null, true);
                if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    logger.LogWarning("DHL từ chối key thứ {Key} (HTTP {Status}) — thử key khác", Array.IndexOf(keys, key) + 1, (int)response.StatusCode);
                    continue;
                }
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("DHL tracking trả HTTP {Status} cho mã {Code}", (int)response.StatusCode, code);
                    return (null, false);
                }
                return (DhlRules.Parse(code, await response.Content.ReadAsStringAsync(ct)), true);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                if (ct.IsCancellationRequested) throw;
                logger.LogWarning(e, "Không gọi được DHL tracking cho mã {Code}", code);
                return (null, false);
            }
        }
        return (null, false);
    }

    /// <summary>Còn lượt trong ngày (giờ Việt Nam) thì trừ 1 lượt.</summary>
    private bool TakeQuota()
    {
        var today = DateOnly.FromDateTime(VietnamTime.Now(clock));
        lock (CountLock)
        {
            if (countDay != today) { countDay = today; countToday = 0; }
            if (countToday >= options.Value.DailyLimit)
            {
                if (countToday == options.Value.DailyLimit) logger.LogWarning("Hết {Limit} lượt tra DHL hôm nay — chỉ dùng hành trình Order_Tracking", options.Value.DailyLimit);
                countToday++;
                return false;
            }
            countToday++;
            return true;
        }
    }

    /// <summary>Test: đếm lượt lại từ đầu.</summary>
    internal static void ResetQuota()
    {
        lock (CountLock) { countDay = default; countToday = 0; keyIndex = 0; }
    }

    private static string CacheKey(string code) => $"dhl:track:{code.ToUpperInvariant()}";
}
