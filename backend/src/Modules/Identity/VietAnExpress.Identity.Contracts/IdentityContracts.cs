namespace VietAnExpress.Identity.Contracts;

/// <summary>Quyền của khách. Tài khoản con có mọi quyền của khách trừ <see cref="AdminOnly"/> (không phân quyền riêng từng người).</summary>
public static class IdentityPermissions
{
    public const string ManageStaff = "account.staff";
    public const string MyTracking = "account.mytracking";
    /// <summary>Tự đổi mật khẩu — tài khoản con không có (admin đặt lại ở trang Tài khoản nhân viên).</summary>
    public const string ChangePassword = "account.password";
    /// <summary>Xem / đánh dấu đã đọc thông báo của Việt An (khách và tài khoản con).</summary>
    public const string Notifications = "account.notifications";
    /// <summary>Soạn, gửi, xóa thông báo cho khách — chỉ quản trị Việt An.</summary>
    public const string AdminNotifications = "admin.notifications";
    /// <summary>Hỗ trợ &amp; sự cố: gửi sự cố vận đơn / yêu cầu hỗ trợ / góp ý, xem / trả lời yêu cầu của mình (khách và tài khoản con).</summary>
    public const string SupportRequests = "account.troubles";
    /// <summary>Xem, trả lời, đổi trạng thái yêu cầu hỗ trợ &amp; sự cố của mọi khách — chỉ quản trị Việt An (vai trò va_admin).</summary>
    public const string AdminSupportRequests = "admin.troubles";
    /// <summary>Nhân viên Việt An (dbo.USERS) đăng nhập portal: chọn / đổi khách để làm thay.</summary>
    public const string ActForCustomer = "vietan.act";
    /// <summary>Nhân viên Việt An: trang Hỗ trợ &amp; góp ý thành trang quản lý — xem, trả lời, đổi trạng thái yêu cầu của khách mình phụ trách.</summary>
    public const string ManageSupportRequests = "vietan.troubles";

    /// <summary>Chỉ tài khoản chính có: quản lý tài khoản con, MyTracking, tự đổi mật khẩu.</summary>
    public static readonly IReadOnlySet<string> AdminOnly = new HashSet<string>(StringComparer.Ordinal) { ManageStaff, MyTracking, ChangePassword };
}

/// <summary>Logo riêng của khách trên shipping mark (TCustomer.Logo_ShippingMark → TCommonFile).</summary>
public interface IShippingMarkLogos
{
    /// <summary>CustomerID → ảnh dạng data URL. Khách không có logo hoặc không tải được ảnh thì không có trong kết quả.</summary>
    Task<IReadOnlyDictionary<long, string>> GetDataUrisAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default);
}

/// <summary>Yêu cầu hủy đơn đã cấp bill (TContact "Portal - Hỗ trợ", chủ đề "Yêu cầu xóa đơn") — Open API tạo / đọc lại.</summary>
/// <param name="Done">CS đã xử lý xong (TContact.Status 3).</param>
/// <param name="LastCsReply">Phản hồi cuối của CS trong luồng trao đổi (lý do từ chối).</param>
public sealed record OrderCancelRequestInfo(int Id, string RequestNo, bool Done, DateTime CreatedAt, string? LastCsReply);

public interface IOrderCancelRequests
{
    /// <summary>Tạo yêu cầu cho khách đang đăng nhập (người dùng hiện tại) với vận đơn <paramref name="bill"/>; null khi không tạo được (bill không thuộc khách…).</summary>
    Task<OrderCancelRequestInfo?> CreateAsync(string bill, string reason, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, OrderCancelRequestInfo>> GetAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);
}

/// <summary>Trang dev Open API: khách (người dùng hiện tại) gửi yêu cầu mở môi trường thật — vào Hỗ trợ &amp; góp ý (TContact) như yêu cầu thường.</summary>
public interface IOpenApiSupportRequests
{
    /// <summary>Trả mã yêu cầu (vd TRB-191); null khi không tạo được.</summary>
    Task<string?> RequestLiveAsync(string account, string? note, CancellationToken cancellationToken = default);
}
