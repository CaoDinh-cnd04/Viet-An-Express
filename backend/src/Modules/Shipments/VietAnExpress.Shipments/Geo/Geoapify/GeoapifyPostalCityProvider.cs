using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VietAnExpress.Shipments.Geo.Geoapify;

/// <summary>
/// Mã bưu chính bắt đầu bằng chữ đang gõ qua Geoapify Autocomplete (type=postcode, lang=en) kèm thành phố / tỉnh — dùng chung key / cấu hình
/// với gợi ý địa chỉ (gõ "9004" ở Mỹ → 90040…90049, 90046 West Hollywood).
/// Kết quả cache ở <see cref="GeoLookupService"/>.
/// </summary>
internal sealed class GeoapifyPostalCityProvider(
    HttpClient http, IOptions<GeoapifyOptions> options, ILogger<GeoapifyPostalCityProvider> logger) : IPostalCityProvider
{
    public async Task<PostalCitiesResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken)
    {
        var key = options.Value.ApiKey.Trim();
        if (key.Length == 0) return PostalCitiesResult.Unavailable;

        var url = $"v1/geocode/autocomplete?text={Uri.EscapeDataString(prefix)}&filter=countrycode:{countryCode.ToLowerInvariant()}" +
                  $"&type=postcode&lang={Lang(countryCode)}&limit=10&format=json&apiKey={Uri.EscapeDataString(key)}";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Geoapify trả HTTP {Status} khi tra thành phố {Country}/{Postal}", (int)response.StatusCode, countryCode, prefix);
                return PostalCitiesResult.Unavailable;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return new PostalCitiesResult(true, GeoapifyParser.PostalCities(doc, countryCode));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(e, "Không gọi được Geoapify khi tra thành phố {Country}/{Postal}", countryCode, prefix);
            return PostalCitiesResult.Unavailable;
        }
    }

    /// <summary>
    /// Indonesia lấy tên tiếng Indonesia như DHL (25/11/2026: 13630 → "Jakarta Timur", tiếng Anh là "East Jakarta" — DHL không nhận);
    /// nước khác tiếng Anh (chữ Latin).
    /// </summary>
    internal static string Lang(string countryCode) => countryCode.Equals("ID", StringComparison.OrdinalIgnoreCase) ? "id" : "en";
}
