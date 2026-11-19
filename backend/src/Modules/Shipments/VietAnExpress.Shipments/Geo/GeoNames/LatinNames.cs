using System.Text;

namespace VietAnExpress.Shipments.Geo.GeoNames;

/// <summary>
/// Tên GeoNames chữ không Latin → chữ Latin (18/11/2026 — người dùng: ô Thành phố / Tỉnh phải là chữ Latin). Chỉ đổi tên chưa phải chữ Latin,
/// tên Latin giữ nguyên (không làm sai chỗ đang đúng). Kirin (RU, UA, BY, BG, RS…) phiên âm theo bảng thông dụng, Ukraina / Bulgaria theo cách
/// phiên âm chính thức của nước đó; tên có sẵn dạng Latin ("София / Sofija") lấy phần Latin; Hangul theo La-tinh hóa chính thức của Hàn Quốc
/// (Revised Romanization, bỏ quy tắc biến âm giữa các âm tiết). Hàm thuần — có test.
/// </summary>
internal static class LatinNames
{
    /// <summary>Chỉ chữ Latin (kể cả có dấu: Latin mở rộng, tiếng Việt); chữ Hàn / Kirin / Hy Lạp… → false. Chuỗi trống → true (không cần đổi).</summary>
    public static bool IsLatin(string? text) =>
        string.IsNullOrEmpty(text) || text.All(c => !char.IsLetter(c) || c <= 'ɏ' || c is >= 'Ḁ' and <= 'ỿ');

    /// <summary>Tên đã Latin → giữ nguyên; có phần Latin sau "/" → lấy phần đó; còn lại phiên âm (không phiên âm được thì giữ nguyên).</summary>
    public static string? ToLatin(string countryCode, string? text)
    {
        if (text is null || IsLatin(text)) return text;
        var latinPart = text.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(p => IsLatin(p));
        if (latinPart is not null) return latinPart;
        var romanized = Romanize(countryCode, text);
        return IsLatin(romanized) ? romanized : text;
    }

    // ---------- Hàn Quốc: chọn đúng cấp thành phố trong dữ liệu GeoNames ----------
    private static readonly string[] KrCitySuffixes = ["특별자치시", "특별시", "광역시", "시"];
    private static readonly string[] KrStateSuffixes = ["특별자치도", "특별자치시", "특별시", "광역시", "도"];

    /// <summary>
    /// Hàn Quốc: placeName là quận / phường (중구, 고덕면) — thành phố là adminName2 dạng "…시" (평택시 → Pyeongtaek),
    /// không có thì adminName1 dạng "…특별시 / …광역시" (서울특별시 → Seoul, 부산광역시 → Busan); bỏ đuôi hành chính trước khi phiên âm.
    /// Null khi không xác định được (giữ placeName).
    /// </summary>
    public static string? KoreanCity(string? admin1, string? admin2)
    {
        var city = admin2?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(t => t.EndsWith('시'));
        if (city is null && admin1 is not null && KrCitySuffixes[..3].Any(admin1.EndsWith)) city = admin1;
        return city is null ? null : StripSuffix(city, KrCitySuffixes);
    }

    /// <summary>Tỉnh Hàn Quốc bỏ đuôi hành chính: 경기도 → 경기 (Gyeonggi), 서울특별시 → 서울 (Seoul).</summary>
    public static string? KoreanState(string? admin1) => admin1 is null ? null : StripSuffix(admin1, KrStateSuffixes);

    private static string StripSuffix(string name, string[] suffixes)
    {
        foreach (var s in suffixes)
            if (name.Length > s.Length && name.EndsWith(s, StringComparison.Ordinal)) return name[..^s.Length];
        return name;
    }

    // ---------- Phiên âm ----------
    public static string Romanize(string countryCode, string text)
    {
        var sb = new StringBuilder(text.Length * 2);
        var wordStart = true;
        foreach (var c in text)
        {
            var hangul = c is >= '가' and <= '힣';
            var latin = hangul ? Hangul(c) : c is >= 'Ѐ' and <= 'ӿ' ? Cyrillic(countryCode, c, wordStart) : null;
            if (latin is null)
            {
                sb.Append(c);
                wordStart = !char.IsLetterOrDigit(c);
                continue;
            }
            if (latin.Length == 0) continue;
            // Hangul không có hoa / thường → viết hoa chữ đầu từ; Kirin giữ hoa / thường gốc.
            var upper = hangul ? wordStart : char.IsUpper(c);
            sb.Append(upper ? char.ToUpperInvariant(latin[0]) + latin[1..] : latin);
            wordStart = false;
        }
        return sb.ToString();
    }

    private static readonly Dictionary<char, string> CyrillicMap = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['ґ'] = "g", ['д'] = "d", ['ђ'] = "dj", ['е'] = "e", ['ё'] = "yo", ['є'] = "ye",
        ['ж'] = "zh", ['з'] = "z", ['и'] = "i", ['і'] = "i", ['ї'] = "yi", ['й'] = "y", ['ј'] = "j", ['к'] = "k", ['л'] = "l", ['љ'] = "lj",
        ['м'] = "m", ['н'] = "n", ['њ'] = "nj", ['о'] = "o", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['ћ'] = "c", ['у'] = "u",
        ['ў'] = "u", ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts", ['ч'] = "ch", ['џ'] = "dz", ['ш'] = "sh", ['щ'] = "shch", ['ъ'] = "", ['ы'] = "y",
        ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya", ['ʼ'] = ""
    };

    private static string? Cyrillic(string countryCode, char c, bool wordStart)
    {
        var lower = char.ToLowerInvariant(c);
        // Ukraina: и → y, г → h; є ї й ю я đầu từ ye yi y yu ya, giữa từ ie i i iu ia (Київ → Kyiv).
        if (countryCode == "UA")
        {
            switch (lower)
            {
                case 'и': return "y";
                case 'г': return "h";
                case 'є': return wordStart ? "ye" : "ie";
                case 'ї': return wordStart ? "yi" : "i";
                case 'й': return wordStart ? "y" : "i";
                case 'ю': return wordStart ? "yu" : "iu";
                case 'я': return wordStart ? "ya" : "ia";
            }
        }
        // Bulgaria: ъ → a, щ → sht.
        if (countryCode == "BG" && lower == 'ъ') return "a";
        if (countryCode == "BG" && lower == 'щ') return "sht";
        return CyrillicMap.GetValueOrDefault(lower);
    }

    // Hangul: âm tiết = phụ âm đầu + nguyên âm + phụ âm cuối.
    private static readonly string[] Initials = ["g", "kk", "n", "d", "tt", "r", "m", "b", "pp", "s", "ss", "", "j", "jj", "ch", "k", "t", "p", "h"];
    private static readonly string[] Vowels = ["a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa", "wae", "oe", "yo", "u", "wo", "we", "wi", "yu", "eu", "ui", "i"];
    private static readonly string[] Finals = ["", "k", "k", "k", "n", "n", "n", "t", "l", "k", "m", "p", "t", "t", "p", "l", "m", "p", "p", "t", "t", "ng", "t", "t", "k", "t", "p", "t"];

    private static string Hangul(char c)
    {
        var code = c - '가';
        return Initials[code / 588] + Vowels[code % 588 / 28] + Finals[code % 28];
    }
}
