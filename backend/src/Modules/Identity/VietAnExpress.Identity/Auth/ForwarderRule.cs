namespace VietAnExpress.Identity.Auth;

/// <summary>
/// Khách forwarder: tên loại khách (TCustomer.CustomerTypeID → danh mục "LoaiKhachHang" của CMS) có chữ "FWD".
/// Forwarder tự khai invoice; khách Shop / cá nhân được chọn "Bỏ qua invoice — nhân viên Việt An khai hộ" (07/12/2026).
/// </summary>
internal static class ForwarderRule
{
    public static bool IsForwarder(string? customerTypeName) =>
        customerTypeName?.Contains("FWD", StringComparison.OrdinalIgnoreCase) == true;
}
