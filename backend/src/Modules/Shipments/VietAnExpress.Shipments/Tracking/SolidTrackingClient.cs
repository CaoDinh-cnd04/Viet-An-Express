using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VietAnExpress.Shipments.Tracking;

internal interface ISolidTracking
{
    bool Enabled { get; }

    /// <summary>Orders.SupplierID của đại lý Solid (Solid:SupplierIds).</summary>
    IReadOnlySet<int> SupplierIds { get; }

    /// <summary>Hành trình Solid theo ConnectAWB; mã không có / Solid lỗi thì không có trong kết quả (không ném lỗi).</summary>
    Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);
}

/// <summary>Gọi API tracking Solid Logistics: GET api/get-tracking-events/con/{mã}.</summary>
internal sealed class SolidTrackingClient(HttpClient http, IOptions<SolidOptions> options, IMemoryCache cache, ILogger<SolidTrackingClient> logger) : ISolidTracking
{
    /// <summary>Số mã hỏi cùng lúc — ít để không bị Solid chặn vì gọi dồn.</summary>
    private const int Parallel = 3;

    public bool Enabled => options.Value.Enabled;

    public IReadOnlySet<int> SupplierIds => HubEzHubs.SupplierIds(options.Value.SupplierIds);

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
                    using var response = await http.GetAsync($"api/get-tracking-events/con/{Uri.EscapeDataString(code)}", ct);
                    if (!response.IsSuccessStatusCode)
                    {
                        logger.LogWarning("Solid tracking trả HTTP {Status} cho mã {Code}", (int)response.StatusCode, code);
                        return;
                    }
                    var track = SolidRules.Parse(code, await response.Content.ReadAsStringAsync(ct));
                    cache.Set(CacheKey(code), track, TimeSpan.FromMinutes(options.Value.CacheMinutes));
                    if (track is not null) result[code] = track;
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
                {
                    if (ct.IsCancellationRequested) throw;
                    logger.LogWarning(e, "Không gọi được Solid tracking cho mã {Code}", code);
                }
            });
        return result;
    }

    private static string CacheKey(string code) => $"solid:track:{code.ToUpperInvariant()}";
}
