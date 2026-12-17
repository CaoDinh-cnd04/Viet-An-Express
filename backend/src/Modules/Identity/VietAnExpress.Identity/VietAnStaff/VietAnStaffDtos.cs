using VietAnExpress.Identity.Auth;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// 1 khách trong danh sách chọn khách của nhân viên Việt An. <see cref="IsNew"/> = khách mới tạo trên portal, CS chưa hoàn thiện ở CMS;
/// <see cref="ManagerName"/> = nhân viên phụ trách (TCustomer.Staff_ID).
/// </summary>
/// <see cref="OutOfScope"/> = khách ngoài phạm vi nhân viên (gợi ý tên công ty của khách mới tìm trên mọi khách, 20/11/2026) —
/// chỉ để biết khách đã có, không làm thay được; kèm người phụ trách để liên hệ.
internal sealed record ActableCustomerDto(long Id, string Code, string CompanyName, string? Phone, string? Address, string? LoginUserName,
    bool IsNew = false, int? ManagerId = null, string? ManagerName = null, bool OutOfScope = false,
    int? CustomerTypeId = null, bool NeedsInfo = false);

/// <summary>Nhân viên sales / CS chọn làm người phụ trách khách mới.</summary>
internal sealed record SupportStaffDto(int Id, string UserName, string FullName);

internal sealed record AssignManagerRequest(int StaffId);

internal sealed record AssignCustomerTypeRequest(int TypeId);

internal sealed record VietAnLoginRequest(string UserName, string Password, bool Remember = false);

internal sealed record ActAsCustomerRequest(long CustomerId);

/// <summary>
/// Đúng mật khẩu → đã gửi mã OTP: <see cref="ChallengeId"/> gửi kèm mã ở bước 2, <see cref="Email"/> đã che bớt.
/// <see cref="NeedEmail"/> = USERS chưa có email: chưa gửi mã, nhân viên tự nhập email ở /auth/vietan/otp-email.
/// </summary>
internal sealed record VietAnOtpChallengeDto(string ChallengeId, string Email, int ExpiresInSeconds, bool NeedEmail = false);

/// <summary>Email nhân viên tự nhập để nhận mã (tài khoản USERS chưa có email).</summary>
internal sealed record SetVietAnOtpEmailRequest(string ChallengeId, string Email);

/// <summary>Bước 1 đăng nhập: có <see cref="Session"/> = hôm nay đã nhập OTP trên trình duyệt này, ngược lại <see cref="Challenge"/> chờ nhập mã.</summary>
internal sealed record VietAnLoginOutcome(VietAnOtpChallengeDto? Challenge, AuthSession? Session = null);

internal sealed record VerifyVietAnOtpRequest(string ChallengeId, string Code);

internal static class VietAnStaffErrors
{
    public static readonly Error VietAnOnly = Error.Forbidden("VIETAN_STAFF_ONLY", "Chức năng chỉ dành cho nhân viên Việt An");

    public static readonly Error InvalidOtpEmail = Error.Validation("OTP_EMAIL_INVALID", "Email không hợp lệ — nhập đúng 1 địa chỉ email");

    public static readonly Error OtpEmailAlreadySet = Error.BusinessRule("VIETAN_EMAIL_ALREADY_SET",
        "Tài khoản đã có email nhận mã OTP — vui lòng đăng nhập lại để nhận mã qua email đó");

    public static readonly Error OtpEmailNotConfigured = Error.BusinessRule("OTP_EMAIL_NOT_CONFIGURED",
        "Máy chủ chưa cấu hình email gửi mã OTP — liên hệ quản trị");

    public static readonly Error OtpEmailFailed = Error.BusinessRule("OTP_EMAIL_FAILED", "Không gửi được email mã OTP — vui lòng thử lại sau ít phút");

    public static readonly Error OtpWrong = Error.Unauthorized("OTP_INVALID", "Mã OTP không đúng");

    public static readonly Error OtpExpired = Error.Unauthorized("OTP_EXPIRED", "Mã OTP đã hết hạn hoặc nhập sai quá nhiều lần — vui lòng đăng nhập lại để nhận mã mới");

    public static readonly Error CannotAssignManager = Error.Forbidden("VIETAN_CANNOT_ASSIGN",
        "Chỉ quản trị / CS được gán nhân viên phụ trách");
    public static readonly Error NewCustomerPaused = Error.Forbidden("NEW_CUSTOMER_PAUSED",
        "Sale đang tạm dừng tạo khách mới — nhờ CS tạo giúp");
    public static readonly Error AssignTypeFailed = Error.BusinessRule("VIETAN_ASSIGN_TYPE_FAILED",
        "Không gán được loại khách — khách đã có loại hoặc CS đã hoàn thiện hồ sơ. Muốn sửa, báo CS sửa trong CMS");
    public static readonly Error AssignFailed = Error.BusinessRule("VIETAN_ASSIGN_FAILED",
        "Không gán được — khách không còn là khách mới (CS đã hoàn thiện ở CMS) hoặc nhân viên không thuộc sales / CS");

    public static readonly Error CustomerOutOfScope = Error.Forbidden("CUSTOMER_OUT_OF_SCOPE",
        "Không tìm thấy khách hoặc khách không do bạn phụ trách");
}
