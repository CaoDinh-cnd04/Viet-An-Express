using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Auth;
using VietAnExpress.Identity.Shared;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Nhân viên Việt An đăng nhập portal bằng USER_NAME / USER_PASSWORD của dbo.USERS (như CMS). Đúng mật khẩu thì chưa cấp phiên:
/// gửi mã OTP 6 số tới email USERS.EMAIL1 (chưa có email → nhân viên tự nhập ở <see cref="SetVietAnOtpEmailCommand"/>),
/// nhập đúng mã ở <see cref="VerifyVietAnOtpCommand"/> mới vào (phiên chưa gắn khách,
/// chọn khách ở bước sau — <see cref="ActAsCustomerCommand"/>). Hôm nay đã nhập OTP trên trình duyệt này (<see cref="VietAnOtpDayPass"/>) thì cấp phiên luôn.
/// </summary>
internal sealed record VietAnLoginCommand(string UserName, string Password, bool Remember, string? OtpDayPass = null) : IRequest<Result<VietAnLoginOutcome>>;

internal sealed class VietAnLoginHandler(
    ICustomersApi customers, LoginAttemptGuard guard, VietAnOtpStore otps, VietAnOtpMailer mailer, ILogger<VietAnLoginHandler> logger,
    SessionService sessions, VietAnOtpDayPass dayPass, VietAnSessionRegistry? activeSessions = null)
    : IRequestHandler<VietAnLoginCommand, Result<VietAnLoginOutcome>>
{
    public async Task<Result<VietAnLoginOutcome>> Handle(VietAnLoginCommand cmd, CancellationToken ct)
    {
        // Khóa tạm riêng (tiền tố vietan:) — không lẫn với tên đăng nhập của khách. Nhập sai OTP cũng tính vào đây.
        var key = VietAnOtp.GuardKey(cmd.UserName);
        if (guard.LockedFor(key) is { } locked) return AuthErrors.LoginLocked(locked);
        var candidates = await customers.FindVietAnUsersAsync(cmd.UserName, ct);
        var agent = candidates.FirstOrDefault(u => VietAnOtp.PasswordMatches(u.Password, cmd.Password));
        if (agent is null)
        {
            // Không ghi mật khẩu — chỉ lý do, để tra log máy chủ khi nhân viên báo "đúng mật khẩu vẫn sai".
            logger.LogWarning("Nhân viên Việt An {UserName} đăng nhập không được: {Reason}", cmd.UserName.Trim(),
                candidates.Count == 0 ? "không có tài khoản USERS đang hoạt động (xem log Customers)" : "sai mật khẩu");
            guard.Failed(key);
            return AuthErrors.InvalidCredentials;
        }

        // Tài khoản dùng chung (vd chi nhánh Huế): không OTP, không đá máy khác — giữ nguyên mã phiên hiện hành (13/11/2026).
        if (VietAnSharedAccounts.IsShared(agent.UserName))
        {
            guard.Succeeded(key);
            logger.LogInformation("Nhân viên Việt An {UserName} đăng nhập tài khoản dùng chung (bỏ OTP, không giới hạn 1 phiên)", agent.UserName);
            return new VietAnLoginOutcome(null, sessions.Start(agent, null, cmd.Remember));
        }

        // Chưa có email nhận mã (USERS.EMAIL1 trống / không phải email): chưa gửi mã — nhân viên tự nhập email ở bước kế
        // (SetVietAnOtpEmailCommand), xác nhận bằng mã gửi tới email đó thì mới lưu vào USERS (16/11/2026).
        // Xét TRƯỚC cookie bỏ OTP trong ngày: email bị xóa thì lần đăng nhập sau vẫn phải nhập lại email.
        if (VietAnOtp.ValidEmail(agent.Email) is not { } to)
        {
            var (placeholder, _) = otps.Issue(agent.Id, agent.UserName, cmd.Remember);
            logger.LogInformation("Nhân viên Việt An {UserName} chưa có email nhận OTP — chờ tự nhập email", agent.UserName);
            return new VietAnLoginOutcome(new VietAnOtpChallengeDto(placeholder, "", (int)VietAnOtpStore.Lifetime.TotalSeconds, NeedEmail: true));
        }
        if (dayPass.IsValid(cmd.OtpDayPass, agent))
        {
            guard.Succeeded(key);
            // Vẫn giữ 1 phiên / nhân viên: máy đang đăng nhập trước đó bị đá ra.
            activeSessions?.Renew(agent.Id);
            return new VietAnLoginOutcome(null, sessions.Start(agent, null, cmd.Remember));
        }

        var sent = await mailer.SendAsync(agent, to, cmd.Remember, null, ct);
        return sent.IsFailure ? sent.Error : new VietAnLoginOutcome(sent.Value);
    }
}

/// <summary>Hàm thuần dùng chung cho bước gửi / nhập mã OTP — có test.</summary>
internal static class VietAnOtp
{
    public static string GuardKey(string userName) => "vietan:" + userName.Trim();

    /// <summary>
    /// USER_PASSWORD như phần mềm cũ (Login.aspx.cs: <c>Utility.Md5AddSecret(pwd) == USER_PASSWORD</c>): MD5 không muối của mật khẩu,
    /// byte băm đổi thẳng ra chuỗi bằng UTF8.GetString (mất byte lỗi thành "�" — cố ý giữ nguyên để khớp dữ liệu đã lưu).
    /// Dòng cũ còn lưu chữ thô (vd "123456") thì so trực tiếp. Phân biệt hoa thường, không cắt khoảng trắng — như phần mềm cũ. So thời gian cố định.
    /// </summary>
    /// .NET Framework (phần mềm cũ) và .NET mới đổi byte lỗi ra số ký tự "�" khác nhau (~3% mật khẩu, vd ketoan.3 — 12/12/2026)
    /// → so MD5 sau khi gộp mỗi dãy "�" liền nhau thành 1 (thử 20.000 mật khẩu: khớp hết).
    public static bool PasswordMatches(string stored, string input) =>
        input.Length > 0
        && (JwtTokenService.FixedTimeEquals(CollapseReplacement(stored), CollapseReplacement(LegacyMd5(input)))
            | JwtTokenService.FixedTimeEquals(stored, input));

    private static string CollapseReplacement(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
            if (c != '�' || sb.Length == 0 || sb[^1] != '�') sb.Append(c);
        return sb.ToString();
    }

    /// <summary>Port <c>PQT.API.Utility.Md5AddSecret</c> của phần mềm cũ.</summary>
    public static string LegacyMd5(string password) => Encoding.UTF8.GetString(MD5.HashData(Encoding.UTF8.GetBytes(password)));

    /// <summary>EMAIL1 có dạng email thì dùng (CMS có thể để chữ khác / nhiều địa chỉ — lấy địa chỉ đầu).</summary>
    public static string? ValidEmail(string? value)
    {
        var first = value?.Split([';', ',', ' '], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return first is not null && first.IndexOf('@') > 0 && first.IndexOf('@') < first.Length - 1 ? first : null;
    }

    /// <summary>Email nhân viên tự nhập: đúng 1 địa chỉ (không danh sách), dạng a@b.c, tối đa 150 ký tự.</summary>
    public static bool IsSingleEmail(string email) =>
        email.Length is > 0 and <= 150 && ValidEmail(email) == email && email.LastIndexOf('.') > email.IndexOf('@') + 1
        && email.IndexOf('@') == email.LastIndexOf('@') && !email.EndsWith('.');

    /// <summary>"thanhtan.vietan@gmail.com" → "th***@gmail.com" — báo cho người đăng nhập biết mã gửi đi đâu mà không lộ đủ địa chỉ.</summary>
    public static string Mask(string email)
    {
        var at = email.IndexOf('@');
        var name = email[..at];
        return (name.Length <= 2 ? name[..1] : name[..2]) + "***" + email[at..];
    }

    public static EmailMessage Email(string to, string fullName, string code, EmailCompany company) =>
        OtpEmail.Build(to, fullName, code, VietAnOtpStore.Lifetime,
            "Nếu không phải bạn đang đăng nhập, hãy đổi mật khẩu trên phần mềm Việt An ngay và báo quản trị.", company);
}
