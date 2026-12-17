using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.DeveloperPortal;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Quản trị (CRM tab Open API) cấp / đặt lại mật khẩu đăng nhập trang dev: mật khẩu tạm 12 ký tự, trả đúng 1 lần,
/// khách phải đổi ở lần đăng nhập đầu; mọi phiên đang mở của khách hết hiệu lực.
/// </summary>
internal sealed record SetOpenApiPortalPasswordCommand(long CustomerId) : IRequest<Result<OpenApiPortalPasswordDto>>;

internal sealed class SetOpenApiPortalPasswordHandler(OpenApiDbContext db, ICurrentUser user, IOptions<OpenApiOptions> options, TimeProvider clock)
    : IRequestHandler<SetOpenApiPortalPasswordCommand, Result<OpenApiPortalPasswordDto>>
{
    public async Task<Result<OpenApiPortalPasswordDto>> Handle(SetOpenApiPortalPasswordCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } staffId) return Result.Failure<OpenApiPortalPasswordDto>(OpenApiErrors.StaffOnly);
        var client = await db.Clients.FirstOrDefaultAsync(x => x.CustomerId == c.CustomerId, ct);
        if (client is null) return Result.Failure<OpenApiPortalPasswordDto>(OpenApiErrors.NotEnabled);

        var password = DevPasswords.Temporary();
        client.PortalPasswordHash = DevPasswords.Hash(password);
        client.PortalMustChange = true;
        client.UpdatedBy = staffId;
        client.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return new OpenApiPortalPasswordDto(client.Account, password, options.Value.DevPortalUrl);
    }
}
