using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.Geo;

/// <summary>
/// Gợi ý mã bưu chính THÊM 1 dòng thành phố của nguồn thứ hai (Geoapify) mỗi mã (18/11/2026 — người dùng: danh sách hiện hết dữ liệu GeoNames,
/// kèm thêm Geoapify; dư dòng cũng được). Dòng GeoNames giữ nguyên. 18/11/2026 chỉ 27 nước GeoNames hay trả phường / quận / tên phố
/// (ID "Braga" thay Bandung, JP "Umeda" thay Osaka, DE "Berlin Friedrichshain"…), 25/11/2026 Mỹ (90046 chỉ Los Angeles, thiếu West Hollywood)
/// rồi mọi nước — người dùng: gọi cả 2 API mỗi lần.
/// Hàm thuần — có test.
/// </summary>
internal static partial class PostalExtraRules
{
    /// <summary>
    /// Dòng thêm cho mã <paramref name="postalCode"/>: chỉ khi nguồn thứ hai trả đúng mã đó và tên thành phố dùng được (<see cref="CityName"/>),
    /// chưa trùng thành phố của dòng GeoNames cùng mã. Tỉnh: nguồn thứ hai nếu chữ Latin, không thì tỉnh của dòng GeoNames đầu tiên.
    /// </summary>
    public static PostalSuggestion? Extra(string countryCode, string postalCode, PostalCity? second, IReadOnlyList<PostalSuggestion> sameCode)
    {
        if (second is null || !SamePostal(second.PostalCode, postalCode)) return null;
        // Trung Quốc: Geoapify trả quận ("Jing'an District", "Pudong") kèm tỉnh — 4 thành phố trực thuộc trung ương thì tỉnh luôn là thành phố
        // (200040 → Shanghai; 201203 "Pudong" → Shanghai, 25/11/2026 — trước giữ "Pudong" vì tên không có chữ District).
        var city = countryCode == "CN" && second.State is { } s && CnMunicipalities.Contains(s.Trim())
            ? s.Trim()
            : CityName(countryCode, second.City);
        if (city is null) return null;
        if (sameCode.Any(s => string.Equals(s.City, city, StringComparison.OrdinalIgnoreCase) && s.Area is null)) return null;
        var first = sameCode.FirstOrDefault();
        return IsLatin(second.State)
            ? new PostalSuggestion(postalCode, city, second.State, second.StateCode, null)
            : new PostalSuggestion(postalCode, city, first?.State, first?.StateCode, null);
    }

    private static readonly HashSet<string> CnMunicipalities = new(["Beijing", "Shanghai", "Tianjin", "Chongqing"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gộp kết quả 3 nguồn gọi cùng lúc (25/11/2026), thứ tự GeoNames → DHL → Geoapify (người dùng chốt): mỗi mã bắt đầu bằng chữ đang gõ,
    /// dòng DHL (<see cref="DhlExtras"/>) rồi dòng Geoapify (<see cref="Extra"/>) đặt sau các dòng đã có cùng mã; mã GeoNames không có → cuối
    /// danh sách. Trùng mã + thành phố với dòng trước thì bỏ. Mã ghi theo dạng GeoNames nếu có.
    /// </summary>
    public static IReadOnlyList<PostalSuggestion> Combine(string countryCode, string typed, IReadOnlyList<PostalSuggestion> items,
        IEnumerable<PostalCity> second, IEnumerable<DhlDct.DhlPostalLocation>? dhl = null)
    {
        var dhlRows = DhlExtras(countryCode, typed, items, dhl ?? []);
        var extras = new List<PostalSuggestion>();
        foreach (var s in second)
        {
            if (s.PostalCode is null || !Compact(s.PostalCode).StartsWith(Compact(typed), StringComparison.OrdinalIgnoreCase)) continue;
            var code = items.FirstOrDefault(i => SamePostal(s.PostalCode, i.PostalCode))?.PostalCode ?? s.PostalCode;
            var sameCode = items.Where(i => SamePostal(i.PostalCode, code)).ToList();
            if (Extra(countryCode, code, s, sameCode) is { } extra && !dhlRows.Concat(extras).Any(e => SameRow(e, extra)))
                extras.Add(extra);
        }
        return Merge(Merge(items, dhlRows), extras);
    }

    /// <summary>
    /// Dòng DHL (dct.dhl.com, 25/11/2026): "JAKARTA TIMUR, KRAMATJATI" → thành phố Jakarta Timur, khu vực Kramatjati (chữ hoa đổi thành hoa
    /// đầu từ); Trung Quốc bỏ đuôi "SHI" (SHENZHEN SHI = SHENZHEN). Trùng mã + thành phố với dòng GeoNames / dòng DHL trước thì bỏ;
    /// tỉnh theo dòng GeoNames đầu tiên cùng mã.
    /// </summary>
    private static List<PostalSuggestion> DhlExtras(string countryCode, string typed, IReadOnlyList<PostalSuggestion> items,
        IEnumerable<DhlDct.DhlPostalLocation> dhl)
    {
        var extras = new List<PostalSuggestion>();
        foreach (var d in dhl)
        {
            if (!Compact(d.PostalCode).StartsWith(Compact(typed), StringComparison.OrdinalIgnoreCase)) continue;
            var parts = d.CityName.Split(',', 2, StringSplitOptions.TrimEntries);
            var city = Title(parts[0]);
            if (countryCode == "CN") city = CnShiSuffix().Replace(city, "");
            if (city.Length == 0) continue;
            var area = parts.Length > 1 && parts[1].Length > 0 ? Title(parts[1]) : null;
            var code = items.FirstOrDefault(i => SamePostal(d.PostalCode, i.PostalCode))?.PostalCode ?? d.PostalCode;
            var first = items.FirstOrDefault(i => SamePostal(i.PostalCode, code));
            var row = new PostalSuggestion(code, city, first?.State, first?.StateCode, area);
            if (!items.Concat(extras).Any(i => SameRow(i, row))) extras.Add(row);
        }
        return extras;
    }

    private static bool SameRow(PostalSuggestion a, PostalSuggestion b) =>
        SamePostal(a.PostalCode, b.PostalCode) && string.Equals(a.City, b.City, StringComparison.OrdinalIgnoreCase);

    private static string Title(string text) =>
        System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Spaces().Replace(text, " ").Trim().ToLowerInvariant());

    [GeneratedRegex(@"(?<=\S)\s+shi$", RegexOptions.IgnoreCase)]
    private static partial Regex CnShiSuffix();

    /// <summary>
    /// Chèn mỗi dòng thêm ngay SAU các dòng cùng mã — GeoNames ưu tiên đứng trước (25/11/2026, người dùng: GeoNames hỗ trợ nhiều nước hơn);
    /// mã không có dòng GeoNames → cuối danh sách.
    /// </summary>
    public static IReadOnlyList<PostalSuggestion> Merge(IReadOnlyList<PostalSuggestion> items, IEnumerable<PostalSuggestion> extras)
    {
        var list = items.ToList();
        foreach (var extra in extras)
        {
            var at = list.FindLastIndex(s => string.Equals(s.PostalCode, extra.PostalCode, StringComparison.OrdinalIgnoreCase));
            if (at < 0) list.Add(extra);
            else list.Insert(at + 1, extra);
        }
        return list;
    }

    /// <summary>"40111" = "40111", "110 00" = "11000" (bỏ khoảng trắng / gạch, không phân biệt hoa thường).</summary>
    public static bool SamePostal(string? a, string b) =>
        a is not null && string.Equals(Compact(a), Compact(b), StringComparison.OrdinalIgnoreCase);

    private static string Compact(string s) => new(s.Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Chỉ chữ Latin (kể cả có dấu); trống → false.</summary>
    public static bool IsLatin(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.All(c => !char.IsLetter(c) || c <= 'ɏ' || c is >= 'Ḁ' and <= 'ỿ');

    /// <summary>
    /// Tên thành phố nguồn thứ hai sau khi cắt chữ thừa: "City of Medan" → Medan, "Perímetro Urbano Barranquilla" → Barranquilla, "Pärnu linn" → Pärnu,
    /// "Odesa Urban Hromada" → Odesa, "Bhimber Tehsil" → Bhimber; Indonesia "Bandung City" / "Kota Bandung" → Bandung (PH "Cebu City" là tên chính thức — giữ).
    /// Null khi trống, không phải chữ Latin hoặc là cấp nhỏ hơn thành phố ("Tugbok District", "Nong Hoi Subdistrict Municipality").
    /// </summary>
    public static string? CityName(string countryCode, string? name)
    {
        if (!IsLatin(name)) return null;
        var city = Spaces().Replace(name!, " ").Trim();
        if (SubCity().IsMatch(city)) return null;
        city = Prefix().Replace(city, "");
        city = Suffix().Replace(city, "");
        if (countryCode == "ID") city = IdCityPrefix().Replace(IdCitySuffix().Replace(city, ""), "");
        city = city.Trim();
        return city.Length == 0 ? null : city;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\b(district|subdistrict|municipality|division)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SubCity();

    [GeneratedRegex(@"^(city of|perímetro urbano)\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();

    [GeneratedRegex(@"(?<=\S)\s+(urban hromada|hromada|linn|tehsil)$", RegexOptions.IgnoreCase)]
    private static partial Regex Suffix();

    [GeneratedRegex(@"(?<=\S)\s+city$", RegexOptions.IgnoreCase)]
    private static partial Regex IdCitySuffix();

    /// <summary>Geoapify tiếng Indonesia: "Kota Bandung" → Bandung (Kota = thành phố).</summary>
    [GeneratedRegex(@"^kota\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex IdCityPrefix();
}
