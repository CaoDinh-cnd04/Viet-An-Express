
namespace VietAnExpress.Customers.Contracts;

/// <summary>
/// Cổng gọi đồng bộ vào module Customers cho module khác (hồ sơ khách ở dbo.TCustomer).
/// Module khác KHÔNG đọc dbo.TCustomer trực tiếp — chỉ qua interface này.
/// </summary>
public interface ICustomersApi
{
    /// <param name="customerId">dbo.TCustomer.CustomerID.</param>
    Task<CustomerSummary?> GetByIdAsync(long customerId, CancellationToken cancellationToken = default);

    /// <summary>Khách theo mã khách (TCustomer.CustomerCode, không phân biệt hoa thường) — vd link MyTracking /tracking/{mã khách}/....</summary>
    Task<CustomerSummary?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Nhiều khách một lần (bỏ mã không tồn tại) — vd lấy email để gửi thông báo.</summary>
    Task<IReadOnlyList<CustomerSummary>> GetByIdsAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nhân viên Việt An phụ trách khách (TCustomer.Staff_ID → USERS) — null khi chưa phân công hoặc nhân viên đã xóa.
    /// Chuẩn bị cho CMS / luồng "nhân viên phụ trách" (backend/docs/CMS_NHAN_VIEN_PHU_TRACH.md); portal chưa hiển thị.
    /// </summary>
    Task<AccountManager?> GetAccountManagerAsync(long customerId, CancellationToken cancellationToken = default);

    /// <summary>Nhân viên phụ trách của nhiều khách một lần (bỏ khách chưa phân công) — vd danh sách yêu cầu ở trang quản trị.</summary>
    Task<IReadOnlyDictionary<long, AccountManager>> GetAccountManagersAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mã khách (CustomerID) trong phạm vi 1 nhân viên: sale phụ trách (TCustomer.Staff_ID = USERS.ID) hoặc nhân viên được gán ở
    /// TCustomer.SubTer (CS — như CMS) — vd nhân viên chỉ xem yêu cầu / đơn của khách mình.
    /// </summary>
    Task<IReadOnlyList<long>> GetCustomerIdsOfManagerAsync(int managerId, CancellationToken cancellationToken = default);

    /// <summary>Khách có thuộc phạm vi nhân viên không (cùng quy tắc <see cref="GetCustomerIdsOfManagerAsync"/>).</summary>
    Task<bool> IsCustomerOfStaffAsync(long customerId, int staffId, CancellationToken cancellationToken = default);

    /// <summary>Nhân viên Việt An còn hoạt động (STATUS = ACTIVE, chưa xóa) có tên đăng nhập này — để đăng nhập portal làm thay khách.</summary>
    Task<IReadOnlyList<VietAnUserLogin>> FindVietAnUsersAsync(string userName, CancellationToken cancellationToken = default);

    /// <summary>Nhân viên Việt An còn hoạt động theo USERS.ID; null = không còn / đã khóa.</summary>
    Task<VietAnUserLogin?> GetVietAnUserAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ghi email nhận mã OTP vào USERS.EMAIL1 — chỉ khi dòng chưa có email hợp lệ (nhân viên tự điền lần đầu đăng nhập portal, 16/11/2026).
    /// false = không ghi (không có nhân viên / đã có email).
    /// </summary>
    Task<bool> SetVietAnUserEmailAsync(int userId, string email, CancellationToken cancellationToken = default);

    /// <summary>Tên đăng nhập nhân viên Việt An (USERS.USER_NAME) theo USERS.ID — vd cột "Người tạo" (MaVanDon.CreateUser). Bỏ id không có.</summary>
    Task<IReadOnlyDictionary<int, string>> GetVietAnUserNamesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default);

    /// <summary>Nhân viên kinh doanh in trên chứng từ: TCustomer.Staff_ID → USERS, như proc in bill hệ thống cũ. Bỏ khách không có nhân viên.</summary>
    Task<IReadOnlyDictionary<long, CustomerSalesName>> GetSalesNamesAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default);

    /// <summary>Tên đăng nhập tài khoản con (TCustomer_NguoiLienLac.TinhCach) theo ID — vd MaVanDon.Customer_Staff_ID. Bỏ id không có tên đăng nhập.</summary>
    Task<IReadOnlyDictionary<long, string>> GetContactLoginNamesAsync(IReadOnlyCollection<long> contactIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tìm khách theo mã / tên / SĐT / tên đăng nhập (<paramref name="query"/> trống = mọi khách), tối đa <paramref name="take"/> dòng.
    /// <paramref name="managerId"/> có giá trị = chỉ khách nhân viên đó phụ trách (TCustomer.Staff_ID). Khách mới đứng đầu, rồi theo mã.
    /// </summary>
    Task<IReadOnlyList<CustomerSummary>> SearchCustomersAsync(string? query, int? managerId, int take, CancellationToken cancellationToken = default);

    /// <summary>
    /// Khách đã có trùng số điện thoại với khách mới đang làm (20/11/2026 — không xét tên): 9 số cuối của từng số trong ô
    /// ContactPhone / Tel / Phone. Mọi khách, kể cả dòng khách mới khác; bỏ <paramref name="excludeId"/>. Không trùng → null.
    /// </summary>
    Task<DuplicateCustomer?> FindDuplicateCustomerAsync(long excludeId, string? phone, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nhân viên Việt An tạo khách mới (khách lần đầu gửi): dòng dbo.TCustomer tạm, chưa có mã khách (CustomerCode trống),
    /// Staff_ID = <paramref name="staffId"/>. Luôn tạo dòng mới (08/12/2026 bỏ dùng lại dòng trống). Trả CustomerID.
    /// </summary>
    Task<long> CreateNewCustomerAsync(int staffId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bill của khách mới <paramref name="current"/> có người gửi là người khác (khác SĐT hồ sơ, không trùng cả tên lẫn địa chỉ) → CustomerID dòng khách mới riêng
    /// (tạo mới, hoặc dòng đã có của cùng người phụ trách). Cùng người / hồ sơ chưa ghi / trùng SĐT khách khác → null.
    /// 0 = phải tạo dòng mới nhưng nhân viên đang bị tạm dừng tạo khách mới.
    /// </summary>
    Task<long?> SplitNewCustomerAsync(CustomerSummary current, NewCustomerInfo sender, int staffId, CancellationToken cancellationToken = default);

    /// <summary>
    /// <paramref name="sender"/> là người khác với người gửi đang giữ khách mới <paramref name="holder"/> (khác SĐT, trừ khi trùng cả tên lẫn
    /// địa chỉ — khách đổi số). Thiếu SĐT bên nào → false. 1 khách mới = 1 người gửi (09/12/2026).
    /// </summary>
    bool IsOtherSender(NewCustomerInfo holder, NewCustomerInfo sender);

    /// <summary>Ghi thông tin người gửi vào hồ sơ khách mới (ô trống giữ giá trị cũ); khách không còn là khách mới → bỏ qua, trả null. Trả tên khách (CustomerName) đã ghi.</summary>
    Task<string?> FillNewCustomerAsync(long customerId, NewCustomerInfo info, int modifiedBy, CancellationToken cancellationToken = default);

    /// <summary>Gán nhân viên phụ trách (TCustomer.Staff_ID) cho khách mới; false = không phải khách mới / nhân viên không thuộc sales, CS.</summary>
    Task<bool> AssignNewCustomerManagerAsync(long customerId, int managerId, int modifiedBy, CancellationToken cancellationToken = default);

    /// <summary>Loại khách của hệ thống cũ (Shop, CN, FWD…) — danh mục nhóm "LoaiKhachHang".</summary>
    Task<IReadOnlyList<CustomerTypeOption>> GetCustomerTypesAsync(CancellationToken cancellationToken = default);

    /// <summary>Gán loại khách cho khách mới, chỉ 1 lần; false = đã có loại / không còn là khách mới / loại không có trong danh mục.</summary>
    Task<bool> SetNewCustomerTypeAsync(long customerId, int typeId, int modifiedBy, CancellationToken cancellationToken = default);

    /// <summary>Nhân viên còn hoạt động có vai trò Sale / CS (dbo.ACL_ROLES) — danh sách chọn người phụ trách khách mới.</summary>
    Task<IReadOnlyList<AccountManager>> GetSupportStaffAsync(CancellationToken cancellationToken = default);
}

/// <summary>Thông tin người gửi ghi vào hồ sơ khách mới.</summary>
public sealed record NewCustomerInfo(string? CompanyName, string? ContactName, string? Phone, string? Address, string? TaxCode, string? Email);

/// <summary>Nhân viên Việt An (dbo.USERS) phụ trách khách. <see cref="Id"/> = USERS.ID = TCustomer.Staff_ID.</summary>
public sealed record AccountManager(int Id, string UserName, string FullName, string? Email, string? Phone, int? BranchId, bool Active);

/// <summary>
/// Nhân viên Việt An đăng nhập portal. <see cref="ViewAllCustomers"/> = vai trò Administrator hoặc ALL (ACL_ROLES — không dùng IS_ADMIN / VIEW_CUSTOMER_ALL)
/// (dbo.ACL_ROLES_USERS, 05/11/2026) — làm thay / xem mọi khách;
/// còn lại chỉ khách có TCustomer.Staff_ID = <see cref="Id"/>. <see cref="Password"/> = USER_PASSWORD (chữ thường như hệ thống cũ).
/// </summary>
/// <param name="Email">USERS.EMAIL1 — nhận mã OTP khi đăng nhập portal; null = chưa có email.</param>
/// <param name="CanAssignManager">vai trò Administrator / CS — được gán nhân viên phụ trách cho khách mới.</param>
/// <param name="IsAdministrator">vai trò Administrator — xem đơn không giới hạn thời gian (nhân viên khác 3 năm gần nhất).</param>
/// <param name="NewCustomerPausedUntil">sale đang bị tạm dừng tạo khách mới, giờ Việt Nam này mở lại; null = tạo được.</param>
/// <param name="IsSales">Có vai trò Sale / Sales — tự tạo khách mới thì tự là NV kinh doanh (không phải chờ gán).</param>
public sealed record VietAnUserLogin(int Id, string UserName, string FullName, bool ViewAllCustomers, string Password, string? Email = null,
    bool CanAssignManager = false, bool IsAdministrator = false, DateTime? NewCustomerPausedUntil = null, bool IsSales = false);

/// <summary>1 loại khách: <paramref name="Id"/> = giá trị lưu ở TCustomer.CustomerTypeID.</summary>
public sealed record CustomerTypeOption(int Id, string Name);

/// <summary>Khách đã có trùng số điện thoại với khách mới (<see cref="ICustomersApi.FindDuplicateCustomerAsync"/>) + tên đăng nhập CMS người phụ trách.</summary>
public sealed record DuplicateCustomer(CustomerSummary Customer, string? ManagerName);

/// <summary>Lỗi trùng khách đã có theo SĐT người gửi — dùng chung lúc lưu nháp / in (Shipments) và lúc tạo khách mới (Identity).</summary>
public static class DuplicateCustomerErrors
{
    public static VietAnExpress.SharedKernel.Results.Error Exists(DuplicateCustomer dup) => Exists(dup.Customer.Code, dup.Customer.CompanyName, dup.ManagerName);

    public static VietAnExpress.SharedKernel.Results.Error Exists(string? code, string name, string? manager) =>
        VietAnExpress.SharedKernel.Results.Error.BusinessRule("CUSTOMER_EXISTS",
            $"Số điện thoại người gửi đã có ở khách \"{name}\"{(string.IsNullOrWhiteSpace(code) ? "" : $" ({code})")}" +
            $"{(string.IsNullOrWhiteSpace(manager) ? "" : $", phụ trách: {manager}")} — không tạo khách mới trùng. " +
            "Khách của bạn thì chọn \"Tiếp tục khách này\"; khách do sale khác phụ trách thì nhờ sale đó hoặc CS tạo đơn");
}

/// <summary>
/// Thông tin khách đủ dùng cho module khác. <see cref="IsNew"/> = khách mới nhân viên Việt An tạo trên portal, CS chưa hoàn thiện
/// (TCustomer.Status trống) — người gửi sửa được, in bill thì ghi tên + SĐT người gửi vào hồ sơ.
/// <see cref="ManagerPending"/> = khách mới chưa được quản trị / CS gán người phụ trách (Staff_ID còn là người tạo).
/// <see cref="SalesPending"/> = chưa gán và người tạo không phải sale → phải gán NV kinh doanh trước khi cấp bill;
/// <see cref="ManagerId"/> / <see cref="ManagerName"/> = người đã được gán phụ trách khách mới (chỉ <c>GetByIdAsync</c> tính 3 trường này).
/// <see cref="NeedsInfo"/> = CMS đang gắn nhãn "Khách mới · Cần bổ sung" (in ô "Khách mới" trên bill A4 liên 2).
/// <see cref="Id"/> = CustomerID, cũng là CustomerID trong dbo.MaVanDon.</summary>
public sealed record CustomerSummary(
    long Id,
    string Code,
    string CompanyName,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Address,
    string? TaxCode,
    string? InvoiceName = null,
    string? LoginUserName = null,
    bool IsNew = false,
    bool ManagerPending = false,
    bool SalesPending = false,
    int? ManagerId = null,
    string? ManagerName = null,
    bool NeedsInfo = false,
    int? CustomerTypeId = null)
{
    /// <summary>Tên công ty trên trang MyTracking: TCustomer.InvoiceCustomerName, trống thì dùng CustomerName.</summary>
    public string TrackingName => string.IsNullOrWhiteSpace(InvoiceName) ? CompanyName : InvoiceName.Trim();
}

/// <summary>Tên nhân viên kinh doanh của khách: <paramref name="FullName"/> = FIRST_NAME + LAST_NAME (bill), <paramref name="LastName"/> = tên ngắn shipping mark: LAST_NAME, trống thì FIRST_NAME, chỉ là phần trong ngoặc thì FIRST_NAME + LAST_NAME (19/11/2026).</summary>
public sealed record CustomerSalesName(string FullName, string? LastName);
