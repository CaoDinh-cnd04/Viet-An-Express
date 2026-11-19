namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Tài khoản nhân viên dùng chung (13/11/2026 người dùng chốt, ghi cứng): đăng nhập bằng mật khẩu USERS như mọi nhân viên nhưng
/// KHÔNG hỏi mã OTP email và KHÔNG giới hạn 1 phiên (nhiều máy đăng nhập cùng lúc, máy mới không đá máy cũ —
/// <see cref="VietAnSessionRegistry"/> không cấp mã phiên mới cho tài khoản này). Chỉ ghi tên đăng nhập; mật khẩu vẫn kiểm tra ở dbo.USERS.
/// Thêm / bớt tài khoản: sửa danh sách dưới đây. Hàm thuần — có test.
/// </summary>
internal static class VietAnSharedAccounts
{
    private static readonly HashSet<string> UserNames = new(StringComparer.OrdinalIgnoreCase) { "vietan.hue" };

    public static bool IsShared(string? userName) => userName is not null && UserNames.Contains(userName.Trim());
}
