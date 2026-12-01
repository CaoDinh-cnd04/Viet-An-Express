using VietAnExpress.Customers.Contracts;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Khách mới nhân viên Việt An tạo trên portal (khách lần đầu gửi, chưa có hồ sơ): dòng dbo.TCustomer tạm, chưa có mã khách.
/// Từ 26/11/2026 nhận ra bằng <c>CustomerCode</c> trống (máy chủ không có khách cũ nào trống mã — người dùng đã kiểm tra); không ghi
/// <c>CustomerSource</c> nữa (trước ghi "Portal - Khách mới" — chữ không có trong danh mục nguồn khách của CMS).
/// CS hoàn thiện hồ sơ ở CMS và đặt mã khách → hết là "khách mới", portal thôi ghi tên / SĐT vào hồ sơ.
/// Hàm thuần — có test.
/// </summary>
internal static class NewCustomerRules
{

    /// <summary>Vai trò (dbo.ACL_ROLES.NAME) được gán nhân viên phụ trách cho khách mới.</summary>
    public static readonly IReadOnlySet<string> AssignerRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Administrator", "CS" };

    /// <summary>Vai trò nhân viên được chọn làm người phụ trách (sales / CS).</summary>
    public static readonly IReadOnlySet<string> SupportRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Sale", "Sales", "CS" };

    /// <summary>Khách mới = chưa có mã khách (TCustomer.CustomerCode trống).</summary>
    public static bool IsNew(string? customerCode) => string.IsNullOrWhiteSpace(customerCode);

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
