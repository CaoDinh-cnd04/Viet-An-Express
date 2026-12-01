using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.Geo.DhlDct;

/// <summary>1 dòng mã bưu chính của DHL: <see cref="CityName"/> đúng như DHL ghi ("JAKARTA TIMUR, KRAMATJATI", "SHENZHEN SHI").</summary>
internal sealed record DhlPostalLocation(string PostalCode, string CityName);

/// <summary>Available = false khi DHL lỗi / chặn (không cache lâu).</summary>
internal sealed record DhlPostalResult(bool Available, IReadOnlyList<DhlPostalLocation> Items)
{
    public static readonly DhlPostalResult Unavailable = new(false, []);
}

/// <summary>
/// Nguồn thứ ba cho gợi ý mã bưu chính (25/11/2026): danh sách mã của DHL ở trang DHL Capability Tool (dct.dhl.com) — chính dữ liệu
/// MyDHL / CS dùng để kiểm tra (13630 → JAKARTA TIMUR, KRAMATJATI; NZ 0604 → các suburb). Gọi cùng lúc GeoNames + Geoapify,
/// gộp bằng <see cref="PostalExtraRules.Combine"/> (sau GeoNames, trước Geoapify).
/// </summary>
internal interface IDhlPostalLocations
{
    Task<DhlPostalResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken);
}

/// <summary>
/// GET dct.dhl.com/data/postLoc?queryBy=2&amp;cntryCd=…&amp;postcdStart=… — API trang DCT tự gọi khi gõ ô Zip Code, không cần key
/// (không phải API công bố chính thức: DHL đổi / chặn thì nguồn này trả Unavailable, 2 nguồn còn lại vẫn chạy).
/// </summary>
internal sealed class DhlDctPostalProvider(HttpClient http, ILogger<DhlDctPostalProvider> logger) : IDhlPostalLocations
{
    private const int Max = 30;

    public async Task<DhlPostalResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken)
    {
        var url = $"data/postLoc?start=0&max={Max}&queryBy=2&cntryCd={Uri.EscapeDataString(countryCode)}&postcdStart={Uri.EscapeDataString(prefix)}";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("DHL DCT trả HTTP {Status} khi tra mã {Country}/{Postal}", (int)response.StatusCode, countryCode, prefix);
                return DhlPostalResult.Unavailable;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return Parse(doc);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning(e, "Không gọi được DHL DCT khi tra mã {Country}/{Postal}", countryCode, prefix);
            return DhlPostalResult.Unavailable;
        }
    }

    /// <summary>{"postalLocationList":{"postalLocation":[{"cityName":"…","postcode":"…"}]}}; có errorCode → Unavailable. Hàm thuần — có test.</summary>
    public static DhlPostalResult Parse(JsonDocument doc)
    {
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return DhlPostalResult.Unavailable;
        if (root.TryGetProperty("errorCode", out var error) && error.ValueKind == JsonValueKind.String) return DhlPostalResult.Unavailable;
        var list = new List<DhlPostalLocation>();
        if (root.TryGetProperty("postalLocationList", out var wrap) && wrap.ValueKind == JsonValueKind.Object
            && wrap.TryGetProperty("postalLocation", out var items) && items.ValueKind == JsonValueKind.Array)
            foreach (var item in items.EnumerateArray())
                if (Str(item, "postcode") is { } code && Str(item, "cityName") is { } city) list.Add(new DhlPostalLocation(code, city));
        return new DhlPostalResult(true, list);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString()?.Trim() is { Length: > 0 } s ? s : null;
}
