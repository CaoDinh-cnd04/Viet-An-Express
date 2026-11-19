using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.Geo;

/// <summary>
/// Gợi ý mã bưu chính THÊM 1 dòng thành phố của nguồn thứ hai (Geoapify) ở các nước GeoNames hay trả phường / quận / tên phố
/// (18/11/2026 — người dùng: danh sách hiện hết dữ liệu GeoNames, kèm thêm Geoapify; dư dòng cũng được). Dòng GeoNames giữ nguyên.
/// Hàm thuần — có test.
/// </summary>
internal static partial class PostalExtraRules
{
    /// <summary>
    /// Nước GeoNames hay trả sai cấp (đo 18/11/2026): ID "Braga" (Bandung), JP "Umeda" (Osaka), TH "Wattana" (Bangkok), PH "Manila CPO - Ermita",
    /// CZ "Nové Město" (Prague), LK "Fort" (Colombo), BD "Dhaka GPO", HR "Sljeme", EE "Kesklinna" (Tallinn), CO "Usaquen" (Bogota), SI, AT, DE
    /// ("Berlin Friedrichshain"), AE, AR, PE, LT, PK, GT, IS; CN (GeoNames thiếu mã Thượng Hải / Quảng Châu); KR, RU, UA, BG, BY (thêm tên tiếng Anh).
    /// </summary>
    public static readonly IReadOnlySet<string> Countries = new HashSet<string>(
    [
        "ID", "JP", "TH", "PH", "SG", "CZ", "LK", "BD", "HR", "EE", "CO", "SI", "AT", "DE", "AE", "AR", "PE", "LT", "PK", "GT", "IS",
        "CN", "KR", "RU", "UA", "BG", "BY"
    ]);

    /// <summary>
    /// Dòng thêm cho mã <paramref name="postalCode"/>: chỉ khi nguồn thứ hai trả đúng mã đó và tên thành phố dùng được (<see cref="CityName"/>),
    /// chưa trùng thành phố của dòng GeoNames cùng mã. Tỉnh: nguồn thứ hai nếu chữ Latin, không thì tỉnh của dòng GeoNames đầu tiên.
    /// </summary>
    public static PostalSuggestion? Extra(string countryCode, string postalCode, PostalCity? second, IReadOnlyList<PostalSuggestion> sameCode)
    {
        if (second is null || !SamePostal(second.PostalCode, postalCode)) return null;
        // Trung Quốc: Geoapify trả quận ("Jing'an District") kèm tỉnh — 4 thành phố trực thuộc trung ương thì tỉnh chính là thành phố (200040 → Shanghai).
        var city = CityName(countryCode, second.City)
            ?? (countryCode == "CN" && second.State is { } s && CnMunicipalities.Contains(s.Trim()) ? s.Trim() : null);
        if (city is null) return null;
        if (sameCode.Any(s => string.Equals(s.City, city, StringComparison.OrdinalIgnoreCase) && s.Area is null)) return null;
        var first = sameCode.FirstOrDefault();
        return IsLatin(second.State)
            ? new PostalSuggestion(postalCode, city, second.State, second.StateCode, null)
            : new PostalSuggestion(postalCode, city, first?.State, first?.StateCode, null);
    }

    private static readonly HashSet<string> CnMunicipalities = new(["Beijing", "Shanghai", "Tianjin", "Chongqing"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Chèn mỗi dòng thêm lên đầu các dòng cùng mã (mã không có dòng GeoNames → cuối danh sách).</summary>
    public static IReadOnlyList<PostalSuggestion> Merge(IReadOnlyList<PostalSuggestion> items, IEnumerable<PostalSuggestion> extras)
    {
        var list = items.ToList();
        foreach (var extra in extras)
        {
            var at = list.FindIndex(s => string.Equals(s.PostalCode, extra.PostalCode, StringComparison.OrdinalIgnoreCase));
            if (at < 0) list.Add(extra);
            else list.Insert(at, extra);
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
    /// "Odesa Urban Hromada" → Odesa, "Bhimber Tehsil" → Bhimber; Indonesia "Bandung City" → Bandung (PH "Cebu City" là tên chính thức — giữ).
    /// Null khi trống, không phải chữ Latin hoặc là cấp nhỏ hơn thành phố ("Tugbok District", "Nong Hoi Subdistrict Municipality").
    /// </summary>
    public static string? CityName(string countryCode, string? name)
    {
        if (!IsLatin(name)) return null;
        var city = Spaces().Replace(name!, " ").Trim();
        if (SubCity().IsMatch(city)) return null;
        city = Prefix().Replace(city, "");
        city = Suffix().Replace(city, "");
        if (countryCode == "ID") city = IdCitySuffix().Replace(city, "");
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
}
