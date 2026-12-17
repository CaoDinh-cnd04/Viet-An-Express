namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Tài khoản book bill của sale: hồ sơ khách tên bắt đầu bằng "===" ("===(Lan Anh - Việt An Hà Nội)", "=====< Thương HN>").
/// Bill gắn vào tài khoản này, hoặc có tên người gửi là tài khoản này (sale làm thay khách ghi tên acc vào ô người gửi),
/// là khách cũ — không in ô "Khách mới" trên bill A4 (10/12/2026 người dùng chốt). Hàm thuần — có test.
/// </summary>
internal static class SalesBookingAccount
{
    public static bool Is(string? name) => name is not null && name.TrimStart().StartsWith("===", StringComparison.Ordinal);
}
