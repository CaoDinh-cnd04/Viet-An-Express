namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Cấu hình Open API (web/docs/OPEN_API.md). Khóa chủ chỉ ở user-secrets / web.config.</summary>
internal sealed class OpenApiOptions
{
    public const string Section = "OpenApi";

    /// <summary>Khóa chủ AES-256 (base64, 32 byte) mã hóa secret của khách trong ApiCredential.SecretCipher. Trống = tắt Open API.</summary>
    public string? SecretKey { get; set; }

    /// <summary>Chuỗi kết nối database vietan_openapi. Trống = lấy ConnectionStrings:Default, đổi database thành <see cref="DefaultDatabase"/>.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Khóa dịch vụ CRM gọi API nhân viên quản lý Open API (header X-VA-Service-Key, ≥ 32 ký tự). Trống = CRM không gọi được.</summary>
    public string? CrmServiceKey { get; set; }

    /// <summary>Địa chỉ trang dev cho khách (ghi kèm mật khẩu tạm gửi khách).</summary>
    public string DevPortalUrl { get; set; } = "https://dev.vietanexpress.com.vn";

    public const string DefaultDatabase = "vietan_openapi";
}
