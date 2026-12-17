using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.OrderData;

/// <summary>
/// Ô MST / CCCD người gửi (16/12/2026, cùng quy tắc web order-form/lib/shipper-tax-id.ts) — Thông tư 142/2026/TT-BTC:
/// MST 10 số, MST chi nhánh 10 số-3 số, CCCD 12 số, người nước ngoài "NN-" + số hộ chiếu. Trống thì hợp lệ (chưa bắt buộc).
/// Giá trị đúng như MST hồ sơ khách (TCustomer.TaxCode) tạm để nguyên — hồ sơ cũ có thể ghi dạng khác. Hàm thuần — có test.
/// </summary>
internal static partial class ShipperTaxIdRule
{
    public const string Code = "SHIPPER_TAX_INVALID";
    public const string Message = "Nhập MST 10 số (chi nhánh: 10 số-3 số), CCCD 12 số, hoặc NN- và số hộ chiếu";

    /// <summary>Như ô trên form khi gõ: chữ in hoa, bỏ khoảng trắng (file Excel ghi "nn- c1234567" / "0310278855 - 001").</summary>
    public static string? Normalize(string? value) =>
        value is null ? null : Regex.Replace(value, @"\s+", "").ToUpperInvariant();

    public static bool Valid(string? value, string? profileTaxCode)
    {
        var v = value?.Trim() ?? "";
        if (v.Length == 0) return true;
        if (!string.IsNullOrWhiteSpace(profileTaxCode) && v == profileTaxCode.Trim()) return true;
        return Pattern().IsMatch(v);
    }

    [GeneratedRegex(@"\A(?:[0-9]{10}|[0-9]{10}-[0-9]{3}|[0-9]{12}|NN-[A-Z0-9]{5,20})\z")]
    private static partial Regex Pattern();
}
