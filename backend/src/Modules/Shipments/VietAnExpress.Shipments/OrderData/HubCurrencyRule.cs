using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.OrderData;

/// <summary>
/// Tiền tệ invoice bắt buộc theo hub Chuyên tuyến (23/11/2026): Singapore (kể cả "Singapore (Tiết Kiệm)", "Sin (Đông Lạnh)") → SGD ·
/// Úc ("AU_AuPost", "AU_Toll…", "Australia") → AUD · EU → EUR · UK → GBP (05/12/2026). Tên hub bỏ phần trong ngoặc, không phân biệt hoa thường.
/// Hub có thể ở dạng "Chuyên tuyến - Singapore" (form) hoặc chỉ "Singapore" (cột HUB file Excel).
/// Form tạo đơn ở web có cùng quy tắc (shared/config/domain.ts hubCurrency). Hàm thuần — có test.
/// </summary>
internal static partial class HubCurrencyRule
{
    public const string Carrier = "Chuyên tuyến";

    private static readonly (Regex Test, string Currency)[] Rules =
    [
        (new Regex("^(singapore|sin)$"), "SGD"),
        (new Regex("^(au_|australia$)"), "AUD"),
        (new Regex("^eu$"), "EUR"),
        (new Regex("^uk$"), "GBP")
    ];

    /// <summary>Tiền tệ bắt buộc; null = không quy định (khách tự chọn).</summary>
    public static string? For(string? carrier, string? hub)
    {
        if (!string.Equals(carrier?.Trim(), Carrier, StringComparison.OrdinalIgnoreCase)) return null;
        var value = hub?.Trim() ?? "";
        var prefix = Carrier + " - ";
        if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) value = value[prefix.Length..];
        var name = Whitespace().Replace(Parenthesis().Replace(value, " "), " ").Trim().ToLowerInvariant();
        return name.Length == 0 ? null : Rules.FirstOrDefault(r => r.Test.IsMatch(name)).Currency;
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthesis();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
