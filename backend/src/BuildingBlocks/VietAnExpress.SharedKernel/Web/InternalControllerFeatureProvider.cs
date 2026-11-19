using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace VietAnExpress.SharedKernel.Web;

/// <summary>
/// MVC mặc định chỉ nhận controller public. Controller của module để internal (quy tắc đóng gói module)
/// nên host thay provider mặc định bằng provider này.
/// </summary>
public sealed class InternalControllerFeatureProvider : ControllerFeatureProvider
{
    protected override bool IsController(TypeInfo typeInfo) =>
        typeInfo is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
        && typeof(ControllerBase).IsAssignableFrom(typeInfo)
        && typeInfo.Name.EndsWith("Controller", StringComparison.Ordinal)
        && !typeInfo.IsDefined(typeof(NonControllerAttribute));
}

/// <summary>Tên policy giới hạn tần suất gọi — endpoint công khai / đăng nhập.</summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Bước mật khẩu (khách, nhân viên, quản trị). Theo IP nhưng rộng tay vì cả văn phòng ra Internet chung 1 IP (12/11/2026);
    /// chống dò mật khẩu từng tài khoản là việc của <c>LoginAttemptGuard</c> (sai 5 lần → khóa tên đăng nhập 5 phút, tái phạm gấp đôi tới 24 giờ).
    /// </summary>
    public const string Login = "login";
    /// <summary>Bước nhập / gửi mã OTP — quota riêng, không ăn lượt của bước mật khẩu; mỗi mã tự hủy sau 5 lần sai (<c>OtpStore</c>).</summary>
    public const string Otp = "otp";
    /// <summary>
    /// Làm mới phiên: access token 5 phút nên mỗi người đang dùng gọi ~5 phút / lần — chung quota đăng nhập thì văn phòng đông người
    /// bị 429 rồi văng ra (12/11/2026). Cần refresh token hợp lệ nên không dò mật khẩu được, chỉ chặn bắn tải.
    /// </summary>
    public const string Refresh = "refresh";
    public const string PublicTracking = "public-tracking";
    /// <summary>Form "Gửi lời nhắn" ở trang chủ (không cần đăng nhập) — chống spam.</summary>
    public const string PublicContact = "public-contact";
    /// <summary>Ảnh công khai (logo / banner MyTracking, ảnh thông báo) — rộng tay cho người xem, chặn quét / bắn tải (11/11/2026).</summary>
    public const string PublicImages = "public-images";
}
