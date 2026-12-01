using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VietAnExpress.Shipments.Tracking;

internal interface ISpxTracking
{
    bool Enabled { get; }

    /// <summary>Hành trình SPX theo mã "SPXSG…"; mã không có / SPX lỗi thì không có trong kết quả (không ném lỗi).</summary>
    Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);
}

/// <summary>Gọi API trang tra cứu spx.sg: GET shipment/order/open/order/get_order_info?spx_tn=…&amp;language_code=en.</summary>
internal sealed class SpxTrackingClient(HttpClient http, IOptions<SpxOptions> options, IMemoryCache cache, ILogger<SpxTrackingClient> logger) : ISpxTracking
{
    /// <summary>Số mã hỏi cùng lúc — ít để không bị SPX chặn vì gọi dồn.</summary>
    private const int Parallel = 3;

    public bool Enabled => options.Value.Enabled;

    public async Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        var result = new System.Collections.Concurrent.ConcurrentDictionary<string, HubEzTrack>(StringComparer.OrdinalIgnoreCase);
        if (!Enabled) return result;
        var missing = new List<string>();
        foreach (var code in codes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (cache.TryGetValue(CacheKey(code), out HubEzTrack? hit)) { if (hit is not null) result[code] = hit; }
            else missing.Add(code);
        }

        await System.Threading.Tasks.Parallel.ForEachAsync(missing,
            new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = cancellationToken },
            async (code, ct) =>
            {
                try
                {
                    using var response = await http.GetAsync($"shipment/order/open/order/get_order_info?spx_tn={Uri.EscapeDataString(code)}&language_code=en", ct);
                    if (!response.IsSuccessStatusCode)
                    {
                        logger.LogWarning("SPX tracking trả HTTP {Status} cho mã {Code}", (int)response.StatusCode, code);
                        return;
                    }
                    var track = SpxRules.Parse(code, await response.Content.ReadAsStringAsync(ct));
                    cache.Set(CacheKey(code), track, TimeSpan.FromMinutes(options.Value.CacheMinutes));
                    if (track is not null) result[code] = track;
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    if (ct.IsCancellationRequested) throw;
                    logger.LogWarning(e, "Không gọi được SPX tracking cho mã {Code}", code);
                }
            });
        return result;
    }

    private static string CacheKey(string code) => $"spx:track:{code.ToUpperInvariant()}";
}
