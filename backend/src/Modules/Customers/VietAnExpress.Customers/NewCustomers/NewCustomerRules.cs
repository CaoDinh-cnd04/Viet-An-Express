using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Customers.Profiles;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Khách mới nhân viên Việt An tạo trên portal (khách lần đầu gửi, chưa có hồ sơ): dòng dbo.TCustomer tạm, in bill đầu tiên
/// thì portal tự đặt mã khách (<see cref="CodeOf"/>). Từ 03/12/2026 nhận ra bằng <c>Status</c> và <c>CustomerTypeID</c> cùng trống
/// (trước: <c>CustomerCode</c> trống) — form khách hàng của CMS luôn ghi 2 cột này khi CS bấm lưu, lúc đó hết là "khách mới" và portal
/// thôi ghi vào hồ sơ. Không ghi <c>CustomerSource</c>.
/// Hàm thuần — có test.
/// </summary>
internal static partial class NewCustomerRules
{

    /// <summary>Vai trò (dbo.ACL_ROLES.NAME) được gán nhân viên phụ trách cho khách mới.</summary>
    public static readonly IReadOnlySet<string> AssignerRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Administrator", "CS" };

    /// <summary>Vai trò nhân viên được chọn làm người phụ trách (sales / CS).</summary>
    public static readonly IReadOnlySet<string> SupportRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Sale", "Sales", "CS" };

    /// <summary>Tạm dừng sale tạo khách mới tới giờ Việt Nam này (04/12/2026 người dùng yêu cầu, 11h thứ Hai tự mở lại). Quản trị / CS không bị.</summary>
    public static readonly DateTime SalePausedUntil = new(2026, 12, 7, 11, 0, 0);

    /// <summary>Giờ mở lại nếu nhân viên là sale (không kiêm quản trị / CS) và còn đang tạm dừng; không thì null.</summary>
    public static DateTime? PausedUntil(IReadOnlyCollection<string?> roleNames, DateTime now) =>
        now < SalePausedUntil && !CanAssign(roleNames) && roleNames.Any(n => n is not null && SalesRoles.Contains(n.Trim())) ? SalePausedUntil : null;

    /// <summary>Khách mới = CS chưa lưu hồ sơ ở CMS (TCustomer.Status trống; từ 04/12/2026 không xét CustomerTypeID vì loại khách gán được ngay lúc tạo bill).</summary>
    public static bool IsNew(int? status) => status is null;

    /// <summary>
    /// Nhãn "Khách mới · Cần bổ sung" (theo CMS vietan_crm newCustomer.ts, 04/12/2026): khách tạo trong <see cref="NeedsInfoDays"/> ngày gần đây
    /// còn thiếu điện thoại (Phone hoặc Tel, có 1 là đủ) / địa chỉ / loại khách — 10/12/2026 người dùng bỏ email, 30 → 14 ngày. Khách CS chưa lưu lần nào (<see cref="IsNew"/>) thì luôn là khách mới dù đã đủ các ô
    /// (08/12/2026 người dùng: chỉ hết khách mới khi CS bổ sung đủ và bấm Update ở CMS — trước khách điền đủ lúc tạo bill thì liên 2 mất ô).
    /// Khách tạo từ <see cref="DebtFieldsFrom"/> (CRM mới chạy, người dùng 08/12/2026: khách cũ thì kệ) xét thêm Công nợ
    /// (CongNo, "0" = Thu trước là đã chọn) và Nhân viên kế toán (Int01).
    /// </summary>
    public static bool NeedsInfo(LegacyCustomer c, DateTime now) =>
        IsNew(c.Status)
        || (c.RegDate is { } created && now - created <= TimeSpan.FromDays(NeedsInfoDays)
            && ((string.IsNullOrWhiteSpace(c.Phone) && string.IsNullOrWhiteSpace(c.Tel))
                || string.IsNullOrWhiteSpace(c.Address1) || c.CustomerTypeId is null
                || (created >= DebtFieldsFrom && (string.IsNullOrWhiteSpace(c.CongNo) || c.AccountingStaffId is null or 0))));

    /// <summary>Số ngày từ lúc tạo khách còn xét thiếu thông tin (10/12/2026, trước 30).</summary>
    public const int NeedsInfoDays = 14;

    /// <summary>Ngày bắt đầu xét Công nợ / NV kế toán cho khách mới (giờ Việt Nam).</summary>
    public static readonly DateTime DebtFieldsFrom = new(2026, 12, 9);

    /// <summary>
    /// Mã khách theo tên người gửi: in hoa, không dấu, bỏ khoảng trắng và ký tự đặc biệt — chung cho khách lẻ, shop, công ty
    /// (kiểu phổ biến nhất trong mã cũ, đo 03/12/2026): "Nguyễn Văn A" → NGUYENVANA · "Công ty TNHH ABC" → CONGTYTNHHABC.
    /// Tên không có chữ Latin → "" (nơi gọi dùng mã khác).
    /// </summary>
    public static string CodeOf(string? name)
    {
        var code = new StringBuilder();
        foreach (var ch in (name ?? "").Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD))
            if (char.IsAsciiLetterOrDigit(ch)) code.Append(char.ToUpper(ch, CultureInfo.InvariantCulture));
        return code.Length > 100 ? code.ToString(0, 100) : code.ToString();
    }

    /// <summary>Mã thử lần lượt tới khi không trùng khách khác: theo tên → thêm số điện thoại che giữa như mã cũ (NGUYENKHANHVI091****103) → thêm CustomerID (chắc chắn không trùng).</summary>
    public static IEnumerable<string> CodeCandidates(string? name, string? phone, long customerId)
    {
        var code = CodeOf(name);
        if (code.Length > 0)
        {
            yield return code;
            if (MaskedPhone(phone) is { } masked) yield return code + masked;
        }
        yield return $"{(code.Length > 0 ? code : "KH")}{customerId.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Tên khách thử lần lượt tới khi không trùng khách khác (CMS / PM gán bill theo đúng tên, trùng tên thì lấy khách đầu tiên):
    /// tên người gửi → thêm số điện thoại che giữa như CS vẫn đặt ("NGUYỄN KHÁNH VI 091****103") → thêm CustomerID.
    /// </summary>
    public static IEnumerable<string> NameCandidates(string name, string? phone, long customerId)
    {
        yield return name;
        var head = name.Length > 225 ? name[..225].TrimEnd() : name; // chừa chỗ phần thêm, cột 250 ký tự
        if (MaskedPhone(phone) is { } masked) yield return $"{head} {masked}";
        yield return $"{head} {customerId.ToString(CultureInfo.InvariantCulture)}";
    }

    /// <summary>Tên khách mới bỏ phần số điện thoại che portal tự thêm — để điền lại người gửi / so tên.</summary>
    public static string PlainName(string name) => MaskedSuffix().Replace(name, "");

    [GeneratedRegex(@"\s+\d{3}\*{4}\d{3}$")]
    private static partial Regex MaskedSuffix();

    /// <summary>"+84 367 869 309" → "036****309"; không đủ 9 số → null.</summary>
    private static string? MaskedPhone(string? phone)
    {
        var digits = new string([.. (phone ?? "").Where(char.IsAsciiDigit)]);
        if (digits.StartsWith("84", StringComparison.Ordinal) && digits.Length == 11) digits = "0" + digits[2..]; // +84 → 0
        return digits.Length >= 9 ? $"{digits[..3]}****{digits[^3..]}" : null;
    }

    /// <summary>
    /// Khách mới chưa được gán người phụ trách: lúc tạo Staff_ID tạm = người tạo (Reg_ID, cột NOT NULL) — còn bằng nhau là chưa gán,
    /// trừ khi quản trị / CS đã gán (<paramref name="assigned"/>, sổ <see cref="NewCustomerAssignments"/>) — gán đúng người tạo vẫn là đã gán.
    /// </summary>
    public static bool ManagerPending(bool isNew, int managerId, int? createdBy, bool assigned = false) =>
        isNew && (managerId <= 0 || (managerId == createdBy && !assigned));

    /// <summary>Vai trò nhân viên kinh doanh — tên in ở mục "NV kinh doanh" trên bill A4 (TCustomer.Staff_ID).</summary>
    public static readonly IReadOnlySet<string> SalesRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Sale", "Sales" };

    /// <summary>
    /// Khách mới phải gán nhân viên kinh doanh trước khi cấp bill (19/11/2026): chưa gán và người đứng tên (người tạo) không phải sale
    /// — CS / quản trị tạo khách mới thì bill sẽ in tên CS ở mục NV kinh doanh. Sale tạo khách mới = tự gán cho chính sale đó.
    /// </summary>
    public static bool SalesPending(bool managerPending, IEnumerable<string?> managerRoles) =>
        managerPending && !managerRoles.Any(n => n is not null && SalesRoles.Contains(n.Trim()));

    public static bool CanAssign(IEnumerable<string?> roleNames) =>
        roleNames.Any(n => n is not null && AssignerRoles.Contains(n.Trim()));

    public static bool IsSupportStaff(IEnumerable<string?> roleNames) =>
        roleNames.Any(n => n is not null && SupportRoles.Contains(n.Trim()));

    /// <summary>Thông tin người gửi → giá trị ghi vào TCustomer: bỏ khoảng trắng thừa, cắt theo độ dài cột, ô trống = NULL.</summary>
    public static NewCustomerInfo Clean(NewCustomerInfo info) => new(
        Clip(info.CompanyName, 250), Clip(info.ContactName, 150), Clip(info.Phone, 150),
        Clip(info.Address, 250), Clip(info.TaxCode, 150), Clip(info.Email, 150));

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
