using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VietAnExpress.Shipments.Geo.Geoapify;

/// <summary>
/// Thành phố theo mã bưu chính qua Geoapify Geocoding (type=postcode, lang=en) — dùng chung key / cấu hình với gợi ý địa chỉ.
/// Kết quả cache ở <see cref="GeoLookupService"/>.
/// </summary>
internal sealed class GeoapifyPostalCityProvider(
    HttpClient http, IOptions<GeoapifyOptions> options, ILogger<GeoapifyPostalCityProvider> logger) : IPostalCityProvider
{
    public async Task<PostalCityResult> CityAsync(string countryCode, string postalCode, CancellationToken cancellationToken)
    {
        var key = options.Value.ApiKey.Trim();
        if (key.Length == 0) return PostalCityResult.Unavailable;

        var url = $"v1/geocode/search?postcode={Uri.EscapeDataString(postalCode)}&filter=countrycode:{countryCode.ToLowerInvariant()}" +
                  $"&type=postcode&lang=en&limit=1&format=json&apiKey={Uri.EscapeDataString(key)}";
        try
        {
            using var response = await http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Geoapify trả HTTP {Status} khi tra thành phố {Country}/{Postal}", (int)response.StatusCode, countryCode, postalCode);
                return PostalCityResult.Unavailable;
            }
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return new PostalCityResult(true, GeoapifyParser.PostalCity(doc, countryCode));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(e, "Không gọi được Geoapify khi tra thành phố {Country}/{Postal}", countryCode, postalCode);
            return PostalCityResult.Unavailable;
        }
    }
}
