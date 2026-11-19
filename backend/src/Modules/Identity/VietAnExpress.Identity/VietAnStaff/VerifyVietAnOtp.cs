using MediatR;
using Microsoft.Extensions.Logging;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Auth;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Bước 2 đăng nhập nhân viên Việt An: nhập mã OTP đã gửi email → cấp phiên (chưa gắn khách). Mã gửi tới email nhân viên tự nhập
/// (<see cref="SetVietAnOtpEmailCommand"/>) thì đúng mã mới lưu email đó vào USERS.EMAIL1.
/// Sai mã tính vào khóa tạm của tên đăng nhập như sai mật khẩu; sai 5 lần với 1 mã thì mã hủy, phải đăng nhập lại.
/// </summary>
internal sealed record VerifyVietAnOtpCommand(string ChallengeId, string Code) : IRequest<Result<AuthSession>>;

internal sealed class VerifyVietAnOtpHandler(
    ICustomersApi customers, SessionService sessions, LoginAttemptGuard guard, VietAnOtpStore otps, VietAnOtpDayPass dayPass,
    ILogger<VerifyVietAnOtpHandler> logger, VietAnSessionRegistry? activeSessions = null)
    : IRequestHandler<VerifyVietAnOtpCommand, Result<AuthSession>>
{
    public async Task<Result<AuthSession>> Handle(VerifyVietAnOtpCommand cmd, CancellationToken ct)
    {
        var (outcome, user) = otps.Verify(cmd.ChallengeId, cmd.Code);
        if (user is not null && guard.LockedFor(VietAnOtp.GuardKey(user.UserName)) is { } locked) return AuthErrors.LoginLocked(locked);
        switch (outcome)
        {
            case VietAnOtpStore.Outcome.Expired:
                return VietAnStaffErrors.OtpExpired;
            case VietAnOtpStore.Outcome.Wrong:
                guard.Failed(VietAnOtp.GuardKey(user!.UserName));
                return VietAnStaffErrors.OtpWrong;
        }

        // Đọc lại nhân viên: trong lúc chờ mã có thể đã bị khóa / đổi mật khẩu trên CMS.
        if (await customers.GetVietAnUserAsync(user!.UserId, ct) is not { } agent) return AuthErrors.InvalidCredentials;
        // Đang xác nhận email tự nhập lần đầu: đúng mã → ghi USERS.EMAIL1 (chỉ khi vẫn còn trống), lần sau mã gửi tới email này.
        if (user.NewEmail is { } email)
        {
            // Lưu không được (vd tài khoản SQL của web không có quyền UPDATE dbo.USERS) vẫn cho vào — lần sau hỏi lại email; ghi log để tra.
            try
            {
                var saved = await customers.SetVietAnUserEmailAsync(agent.Id, email, ct);
                logger.LogInformation("Nhân viên Việt An {UserName} (USERS.ID {Id}) tự nhập email nhận OTP {Email}: {Result}", agent.UserName, agent.Id, email,
                    saved ? "đã ghi USERS.EMAIL1" : "không ghi (USERS.EMAIL1 đã có email hoặc không còn dòng)");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Không ghi được USERS.EMAIL1 cho nhân viên {UserName} (USERS.ID {Id})", agent.UserName, agent.Id);
            }
        }
        guard.Succeeded(VietAnOtp.GuardKey(user.UserName));
        // 1 phiên / nhân viên: mã phiên mới → máy đang đăng nhập trước đó bị đá ra.
        activeSessions?.Renew(agent.Id);
        return sessions.Start(agent, null, user.Remember) with { OtpDayPass = dayPass.Issue(agent) };
    }
}
