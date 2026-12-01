using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.Geo;

/// <summary>Tra cứu địa lý cho form tạo đơn / import — điểm vào duy nhất mà API và các handler dùng.</summary>
internal interface IGeoLookup
{
    Task<IReadOnlyList<CountryInfo>> GetCountriesAsync(CancellationToken cancellationToken);

    /// <summary>Null khi không tìm thấy, nước chưa được hỗ trợ hoặc nguồn tạm lỗi.</summary>
    Task<PostalInfo?> LookupPostalAsync(string countryCode, string postalCode, CancellationToken cancellationToken);

    /// <summary>
    /// Gợi ý mã bưu chính khi khách đang gõ: mã bắt đầu bằng <paramref name="prefix"/> (≥ 2 ký tự). Không có mã nào bắt đầu như vậy
    /// (vd Anh gõ đủ "SW1A 1AA" mà nguồn chỉ có "SW1A") → tra đúng mã như <see cref="LookupPostalAsync"/>. Rỗng khi nguồn tạm lỗi.
    /// </summary>
    Task<IReadOnlyList<PostalSuggestion>> SearchPostalAsync(string countryCode, string prefix, CancellationToken cancellationToken);

    /// <summary>Gợi ý địa chỉ trong 1 nước theo chữ khách gõ. Rỗng khi chữ quá ngắn, chưa cấu hình hoặc nguồn tạm lỗi.</summary>
    Task<IReadOnlyList<AddressSuggestion>> SuggestAddressesAsync(string countryCode, string query, CancellationToken cancellationToken, string? postal = null);
}

/// <summary>
/// Điều phối tra cứu địa lý:
/// - Danh sách nước + mã điện thoại: bộ dữ liệu world-countries (nguồn gốc của REST Countries) qua CDN jsDelivr — cache 1 ngày.
///   (REST Countries v3.1 đã ngừng, v5 bắt buộc API key.) Ghim phiên bản để dữ liệu không tự đổi.
/// - Mã bưu chính: chuẩn hóa + kiểm tra đầu vào, cache, rồi hỏi <see cref="IPostalCodeProvider"/> (hiện là GeoNames);
///   mã đầy đủ không có dữ liệu thì thử phần đầu của mã. Có kết quả cache 7 ngày, không có cache 6 giờ, nguồn lỗi không cache.
/// - Gợi ý mã bưu chính khi gõ: gọi cùng lúc <see cref="IPostalCodeProvider.SearchAsync"/> (GeoNames), <see cref="IPostalCityProvider"/> (Geoapify)
///   và <see cref="DhlDct.IDhlPostalLocations"/> (DHL dct.dhl.com), gộp bằng <see cref="PostalExtraRules.Combine"/> (thứ tự GeoNames → DHL → Geoapify)
///   (25/11/2026), cache 1 ngày theo nước + chữ gõ (1 nguồn lỗi: 10 phút).
/// - Gợi ý địa chỉ: <see cref="IAddressSuggestionProvider"/> (hiện là Geoapify), cache 1 ngày theo nước + chữ gõ để tiết kiệm lượt gọi.
/// API ngoài lỗi / chậm thì trả rỗng, không làm hỏng form tạo đơn.
/// </summary>
internal sealed partial class GeoLookupService(
    HttpClient http, IPostalCodeProvider postalProvider, IAddressSuggestionProvider addressProvider, IPostalCityProvider cityProvider,
    IMemoryCache cache, ILogger<GeoLookupService> logger, DhlDct.IDhlPostalLocations? dhlPostal = null) : IGeoLookup
{
    public const string CountriesUrl = "https://cdn.jsdelivr.net/npm/world-countries@5.1.0/countries.json";

    [GeneratedRegex("^[A-Z0-9][A-Z0-9 -]{1,11}$")]
    private static partial Regex PostalPattern();

    public async Task<IReadOnlyList<CountryInfo>> GetCountriesAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue("geo:countries", out IReadOnlyList<CountryInfo>? cached) && cached is not null) return cached;
        try
        {
            await using var stream = await http.GetStreamAsync(CountriesUrl, cancellationToken);
            var countries = GeoParsers.ParseCountries(await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken));
            if (countries.Count > 0) cache.Set("geo:countries", countries, TimeSpan.FromDays(1));
            return countries;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(e, "Không lấy được danh sách quốc gia (world-countries)");
            // Nhớ lỗi 5 phút: mạng ngoài chậm / lỗi thì các yêu cầu sau không phải chờ lại tới hết thời gian (23/11/2026).
            cache.Set("geo:countries", (IReadOnlyList<CountryInfo>)[], TimeSpan.FromMinutes(5));
            return [];
        }
    }

    public async Task<PostalInfo?> LookupPostalAsync(string countryCode, string postalCode, CancellationToken cancellationToken)
    {
        if (GeoParsers.NormalizePostal(countryCode, postalCode) is not { } normalized || !PostalPattern().IsMatch(normalized.PostalCode)) return null;
        var (cc, postal) = normalized;

        var key = $"geo:postal:{cc}:{postal}";
        if (cache.TryGetValue(key, out PostalInfo? cached)) return cached;

        PostalInfo? info = null;
        foreach (var candidate in GeoParsers.PostalCandidates(cc, postal))
        {
            var result = await postalProvider.LookupAsync(cc, candidate, cancellationToken);
            if (result.Status == PostalLookupStatus.Unavailable) return null; // lỗi tạm thời → không cache, lần sau thử lại
            if (result.Info is { } found)
            {
                info = found with { PostalCode = postal };
                break;
            }
        }
        cache.Set(key, info, info is null ? TimeSpan.FromHours(6) : TimeSpan.FromDays(7));
        return info;
    }

    public async Task<IReadOnlyList<PostalSuggestion>> SearchPostalAsync(string countryCode, string prefix, CancellationToken cancellationToken)
    {
        if (GeoParsers.NormalizePostal(countryCode, prefix) is not { } normalized || !PostalPattern().IsMatch(normalized.PostalCode)) return [];
        var (cc, postal) = normalized;

        var key = $"geo:postal-search:{cc}:{postal}";
        if (cache.TryGetValue(key, out IReadOnlyList<PostalSuggestion>? cached) && cached is not null) return cached;

        // Gọi cùng lúc 3 nguồn (25/11/2026): GeoNames + Geoapify + DHL (dct.dhl.com) tìm theo chữ đang gõ, gộp lại
        // (PostalExtraRules.Combine) — GeoNames trước, mỗi mã thêm dòng DHL rồi dòng Geoapify chưa trùng.
        var geoNamesTask = postalProvider.SearchAsync(cc, postal, cancellationToken);
        var secondTask = cityProvider.SearchAsync(cc, postal, cancellationToken);
        var dhlTask = dhlPostal?.SearchAsync(cc, postal, cancellationToken) ?? Task.FromResult(DhlDct.DhlPostalResult.Unavailable);
        await Task.WhenAll(geoNamesTask, secondTask, dhlTask);
        var (result, second, dhl) = (geoNamesTask.Result, secondTask.Result, dhlTask.Result);
        if (!result.Available && !second.Available && !dhl.Available) return [];

        IReadOnlyList<PostalSuggestion> items = result.Items;
        if (result.Available && items.Count == 0 && await LookupPostalAsync(cc, postal, cancellationToken) is { } info)
            items = info.Places.Select(p => new PostalSuggestion(info.PostalCode, p.City, p.State, p.StateCode, p.Area)).ToList();
        items = PostalExtraRules.Combine(cc, postal, items, second.Items, dhl.Items);
        // 1 nguồn lỗi / hết lượt → vẫn trả nguồn còn lại; cache 10 phút để lần sau có đủ mà không gọi GeoNames liên tục (1000 lượt / giờ).
        cache.Set(key, items, result.Available && second.Available && dhl.Available ? TimeSpan.FromDays(1) : TimeSpan.FromMinutes(10));
        return items;
    }

    public async Task<IReadOnlyList<AddressSuggestion>> SuggestAddressesAsync(string countryCode, string query, CancellationToken cancellationToken, string? postal = null)
    {
        if (GeoParsers.NormalizeAddressQuery(countryCode, query) is not { } normalized) return [];
        var (cc, text) = normalized;

        // Đã có mã bưu chính → ghép vào chữ tìm để đưa địa chỉ đúng vùng lên đầu (NZ "70 Park Road 0604" → Titirangi, 21/11/2026);
        // không có kết quả thì tìm lại không kèm mã. Không ghép tên thành phố: tên GeoNames lệch (Huia) làm Geoapify xếp sai.
        if (postal is not null && GeoParsers.NormalizePostal(cc, postal) is { } p && PostalPattern().IsMatch(p.PostalCode)
            && await SuggestAsync(cc, $"{text} {p.PostalCode}", cancellationToken) is { Count: > 0 } near)
            return near;
        return await SuggestAsync(cc, text, cancellationToken);
    }

    private async Task<IReadOnlyList<AddressSuggestion>> SuggestAsync(string cc, string text, CancellationToken cancellationToken)
    {
        var key = $"geo:address:{cc}:{text.ToLowerInvariant()}";
        if (cache.TryGetValue(key, out IReadOnlyList<AddressSuggestion>? cached) && cached is not null) return cached;

        var result = await addressProvider.SuggestAsync(cc, text, cancellationToken);
        if (result.Available) cache.Set(key, result.Items, TimeSpan.FromDays(1));
        return result.Items;
    }
}
