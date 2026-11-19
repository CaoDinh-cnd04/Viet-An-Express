using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Shared;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Cấp mã + gửi email OTP nhân viên (bước mật khẩu và bước tự nhập email lần đầu). Dev trên laptop chưa cấu hình SMTP → ghi mã ra log backend;
/// máy chủ (Production) bắt buộc gửi email.
/// </summary>
internal sealed class VietAnOtpMailer(VietAnOtpStore otps, IEmailSender email, EmailCompany company, IHostEnvironment env, ILogger<VietAnOtpMailer> logger)
{
    public async Task<Result<VietAnOtpChallengeDto>> SendAsync(VietAnUserLogin agent, string to, bool remember, string? newEmail, CancellationToken ct)
    {
        var logOnly = env.IsDevelopment() && !email.IsConfigured;
        if (!email.IsConfigured && !logOnly) return VietAnStaffErrors.OtpEmailNotConfigured;

        var (challengeId, code) = otps.Issue(agent.Id, agent.UserName, remember, newEmail);
        var challenge = new VietAnOtpChallengeDto(challengeId, VietAnOtp.Mask(to), (int)VietAnOtpStore.Lifetime.TotalSeconds);
        if (logOnly)
        {
            logger.LogWarning("[Dev] Mã OTP đăng nhập của nhân viên {UserName} ({Email}): {Code}", agent.UserName, to, code);
            return challenge;
        }
        try
        {
            await email.SendAsync(VietAnOtp.Email(to, agent.FullName, code, company), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Không gửi được email OTP cho nhân viên {UserName}", agent.UserName);
            return VietAnStaffErrors.OtpEmailFailed;
        }
        if (env.IsDevelopment()) logger.LogInformation("[Dev] Đã gửi mã OTP nhân viên {UserName} tới {Email}: {Code}", agent.UserName, to, code);
        return challenge;
    }
}
