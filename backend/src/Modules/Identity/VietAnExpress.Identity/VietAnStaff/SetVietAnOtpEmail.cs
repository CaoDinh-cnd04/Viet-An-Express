using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Auth;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Nhân viên Việt An đúng mật khẩu nhưng USERS.EMAIL1 chưa có email (<see cref="VietAnOtpChallengeDto.NeedEmail"/>): tự nhập email nhận mã →
/// gửi mã xác nhận tới chính email đó. Email chỉ được ghi vào USERS.EMAIL1 khi nhập đúng mã (<see cref="VerifyVietAnOtpCommand"/>).
/// Tài khoản đã có email thì không cho đổi ở đây (đổi email: quản trị sửa trên phần mềm Việt An). 16/11/2026.
/// </summary>
internal sealed record SetVietAnOtpEmailCommand(string ChallengeId, string Email) : IRequest<Result<VietAnOtpChallengeDto>>;

internal sealed class SetVietAnOtpEmailHandler(ICustomersApi customers, LoginAttemptGuard guard, VietAnOtpStore otps, VietAnOtpMailer mailer)
    : IRequestHandler<SetVietAnOtpEmailCommand, Result<VietAnOtpChallengeDto>>
{
    public async Task<Result<VietAnOtpChallengeDto>> Handle(SetVietAnOtpEmailCommand cmd, CancellationToken ct)
    {
        if (otps.Peek(cmd.ChallengeId) is not { } pending) return VietAnStaffErrors.OtpExpired;
        if (guard.LockedFor(VietAnOtp.GuardKey(pending.UserName)) is { } locked) return AuthErrors.LoginLocked(locked);
        var email = cmd.Email?.Trim() ?? "";
        if (!VietAnOtp.IsSingleEmail(email)) return VietAnStaffErrors.InvalidOtpEmail;

        // Đọc lại: trong lúc nhập có thể đã bị khóa, hoặc quản trị vừa điền email trên CMS → không cho tự đặt email khác.
        if (await customers.GetVietAnUserAsync(pending.UserId, ct) is not { } agent) return AuthErrors.InvalidCredentials;
        if (VietAnOtp.ValidEmail(agent.Email) is not null) return VietAnStaffErrors.OtpEmailAlreadySet;

        return await mailer.SendAsync(agent, email, pending.Remember, email, ct);
    }
}
