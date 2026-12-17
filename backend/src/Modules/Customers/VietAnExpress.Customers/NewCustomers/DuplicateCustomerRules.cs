using VietAnExpress.Customers.Contracts;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Khách mới trùng khách đã có (20/11/2026, người dùng chốt): chỉ xét **số điện thoại** người gửi — không xét tên (khách cá nhân hay để
/// tên thường "Nguyễn Văn A", nhiều người trùng tên). So 9 số cuối của từng số: bỏ +84 / 0 đầu, khoảng trắng, dấu chấm, ngoặc; ô cũ hay
/// ghi nhiều số ("0939669111- 0886699382", "0909 123 456 / 0912 345 678") thì tách từng số. Hàm thuần — có test.
/// </summary>
internal static class DuplicateCustomerRules
{
    public const int PhoneKeyLength = 9;

    /// <summary>
    /// 9 số cuối của từng số điện thoại trong ô. Tách nhiều số theo , ; / | và theo dấu "-" khi mỗi phần đủ 9 số
    /// ("0939669111- 0886699382"); "-" bên trong 1 số ("028-3823-1234") giữ là 1 số. Số dưới 9 chữ số bỏ qua (dễ trùng nhầm).
    /// </summary>
    public static IReadOnlyList<string> PhoneKeys(string? value)
    {
        var keys = new List<string>();
        foreach (var piece in (value ?? "").Split([',', ';', '/', '|'], StringSplitOptions.RemoveEmptyEntries))
        {
            var compact = new string([.. piece.Where(ch => char.IsAsciiDigit(ch) || ch == '-')]).Trim('-');
            var parts = compact.Split('-', StringSplitOptions.RemoveEmptyEntries);
            var numbers = parts.Length > 1 && parts.All(p => p.Length >= PhoneKeyLength)
                ? parts
                : [compact.Replace("-", "", StringComparison.Ordinal)];
            keys.AddRange(numbers.Where(n => n.Length >= PhoneKeyLength).Select(n => n[^PhoneKeyLength..]));
        }
        return [.. keys.Distinct()];
    }

    /// <summary>
    /// Người gửi của bill là người khác với khách mới đã ghi hồ sơ: SĐT khác, trừ khi trùng cả tên lẫn địa chỉ (cùng khách, đổi số).
    /// Chỉ trùng tên thì vẫn là người khác — khách cá nhân hay trùng tên. So tên / địa chỉ không phân biệt hoa thường, dấu, khoảng trắng.
    /// </summary>
    public static bool IsOtherSender(CustomerSummary profile, NewCustomerInfo sender) =>
        IsOtherSender(new NewCustomerInfo(profile.CompanyName, null, profile.Phone, profile.Address, null, null), sender);

    /// <summary>Như trên, người gửi đang giữ khách mới lấy từ hồ sơ hoặc nháp đã lưu (<paramref name="holder"/>).</summary>
    public static bool IsOtherSender(NewCustomerInfo holder, NewCustomerInfo sender)
    {
        if (PhoneKeys(holder.Phone).Count == 0 || PhoneKeys(sender.Phone) is not { Count: > 0 } keys || SamePhone(keys, holder.Phone)) return false;
        return !(SameText(holder.CompanyName, sender.CompanyName) && SameText(holder.Address, sender.Address));
    }

    private static bool SameText(string? a, string? b) =>
        NewCustomerRules.CodeOf(a) is { Length: > 0 } key && key == NewCustomerRules.CodeOf(b);

    /// <summary>2 ô số điện thoại có chung ít nhất 1 số.</summary>
    public static bool SamePhone(IReadOnlyCollection<string> keys, string? other) =>
        keys.Count > 0 && PhoneKeys(other).Any(keys.Contains);
}
