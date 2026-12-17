using System.Net;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// Xem lại secret đang dùng của 1 môi trường (chủ dự án duyệt 17/12/2026): phải nhập lại mật khẩu đăng nhập,
/// mọi lần xem (kể cả sai mật khẩu) ghi ApiRequestLog endpoint dev.secret.view. Secret lưu mã hóa AES nên giải mã được.
/// </summary>
internal sealed record RevealDevSecretCommand(int ClientId, bool IsTest, string? Password, IPAddress? Ip) : IRequest<Result<DevSecretDto>>;

internal sealed class RevealDevSecretHandler(OpenApiDbContext db, OpenApiSecrets secrets, DevLoginGuard guard, TimeProvider clock)
    : IRequestHandler<RevealDevSecretCommand, Result<DevSecretDto>>
{
    public async Task<Result<DevSecretDto>> Handle(RevealDevSecretCommand c, CancellationToken ct)
    {
        var client = await db.Clients.AsNoTracking().Where(x => x.Id == c.ClientId)
            .Select(x => new
            {
                x.Account, x.PortalPasswordHash,
                Cipher = x.Credentials.Where(k => k.IsTest == c.IsTest && k.Status == ApiCredential.Active).Select(k => k.SecretCipher).FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);
        if (client is null) return Result.Failure<DevSecretDto>(DevErrors.NotFound);
        if (guard.LockedUntil(client.Account) is not null) return Result.Failure<DevSecretDto>(DevErrors.Locked);

        var ok = DevPasswords.Verify(client.PortalPasswordHash, c.Password ?? "");
        await DevAudit.WriteAsync(db, clock, c.ClientId, c.IsTest, OpenApiEndpoints.DevSecretView,
            ok ? OpenApiResult.Success : OpenApiResult.AccountInvalid, c.Ip, ok ? "Xem secret trên trang dev" : "Xem secret: sai mật khẩu", ct);
        if (!ok)
        {
            guard.Fail(client.Account);
            return Result.Failure<DevSecretDto>(DevErrors.WrongPassword);
        }
        if (client.Cipher is null) return Result.Failure<DevSecretDto>(DevErrors.EnvClosed);
        return new DevSecretDto(client.Account + (c.IsTest ? OpenApiAuthRules.TestSuffix : ""), secrets.Decrypt(client.Cipher));
    }
}
