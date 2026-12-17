using System.Net;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// Đăng nhập trang dev bằng tài khoản API (VA290774, nhận cả dạng "-TEST") + mật khẩu quản trị cấp ở CRM.
/// Phiên 8 giờ, "Ghi nhớ" 14 ngày. Mỗi lần thử ghi ApiRequestLog (endpoint dev.login) để khách / CS xem.
/// </summary>
internal sealed record DevLoginCommand(DevLoginRequest Body, IPAddress? Ip) : IRequest<Result<DevSessionDto>>;

internal sealed class DevLoginHandler(OpenApiDbContext db, OpenApiSecrets secrets, DevLoginGuard guard, TimeProvider clock)
    : IRequestHandler<DevLoginCommand, Result<DevSessionDto>>
{
    public async Task<Result<DevSessionDto>> Handle(DevLoginCommand c, CancellationToken ct)
    {
        if (!secrets.Enabled) return Result.Failure<DevSessionDto>(DevErrors.Disabled);
        var account = (c.Body.Account ?? "").Trim().ToUpperInvariant();
        if (account.EndsWith(OpenApiAuthRules.TestSuffix, StringComparison.OrdinalIgnoreCase)) account = account[..^OpenApiAuthRules.TestSuffix.Length];
        if (account.Length is 0 or > 20 || string.IsNullOrEmpty(c.Body.Password)) return Result.Failure<DevSessionDto>(DevErrors.LoginFailed);
        if (guard.LockedUntil(account) is not null) return Result.Failure<DevSessionDto>(DevErrors.Locked);

        var client = await db.Clients.AsNoTracking().Where(x => x.Account == account)
            .Select(x => new { x.Id, x.PortalPasswordHash, x.PortalMustChange }).FirstOrDefaultAsync(ct);
        var ok = client is not null && DevPasswords.Verify(client.PortalPasswordHash, c.Body.Password);
        await DevAudit.WriteAsync(db, clock, client?.Id, false, OpenApiEndpoints.DevLogin,
            ok ? OpenApiResult.Success : OpenApiResult.AccountInvalid, c.Ip, ok ? null : "Đăng nhập trang dev sai tài khoản / mật khẩu", ct);
        if (!ok)
        {
            guard.Fail(account);
            return Result.Failure<DevSessionDto>(DevErrors.LoginFailed);
        }
        guard.Success(account);
        var expires = clock.GetUtcNow().Add(c.Body.Remember ? TimeSpan.FromDays(14) : TimeSpan.FromHours(8));
        return new DevSessionDto(DevSessionToken.Create(secrets, client!.Id, client.PortalPasswordHash, expires), expires, client.PortalMustChange);
    }
}

/// <summary>Ghi 1 dòng ApiRequestLog cho thao tác trên trang dev (đăng nhập, xem secret).</summary>
internal static class DevAudit
{
    public static async Task WriteAsync(OpenApiDbContext db, TimeProvider clock, int? clientId, bool isTest, byte endpoint,
        OpenApiResult result, IPAddress? ip, string? detail, CancellationToken ct)
    {
        db.RequestLogs.Add(new ApiRequestLog
        {
            RequestId = Guid.NewGuid(), At = clock.GetUtcNow().UtcDateTime, ClientId = clientId, IsTest = isTest,
            EndpointId = endpoint, ResultCodeId = result.Id, HttpStatus = (short)result.Status,
            ClientIp = OpenApiRequestLogMiddleware.IpBytes(ip), ErrorDetail = detail
        });
        await db.SaveChangesAsync(ct);
    }
}
