using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Khách đổi mật khẩu trang dev (bắt buộc ở lần đầu). Phiên cũ hết hiệu lực, trả phiên mới. Không đụng secret key.</summary>
internal sealed record ChangeDevPasswordCommand(int ClientId, DevChangePasswordRequest Body) : IRequest<Result<DevSessionDto>>;

internal sealed class ChangeDevPasswordHandler(OpenApiDbContext db, OpenApiSecrets secrets, TimeProvider clock)
    : IRequestHandler<ChangeDevPasswordCommand, Result<DevSessionDto>>
{
    public async Task<Result<DevSessionDto>> Handle(ChangeDevPasswordCommand c, CancellationToken ct)
    {
        var client = await db.Clients.FirstOrDefaultAsync(x => x.Id == c.ClientId, ct);
        if (client is null) return Result.Failure<DevSessionDto>(DevErrors.NotFound);
        if (!DevPasswords.Verify(client.PortalPasswordHash, c.Body.Current ?? "")) return Result.Failure<DevSessionDto>(DevErrors.WrongPassword);
        var next = c.Body.New ?? "";
        if (!Strong(next) || next == c.Body.Current) return Result.Failure<DevSessionDto>(DevErrors.WeakPassword);

        client.PortalPasswordHash = DevPasswords.Hash(next);
        client.PortalMustChange = false;
        await db.SaveChangesAsync(ct);
        var expires = clock.GetUtcNow().AddHours(8);
        return new DevSessionDto(DevSessionToken.Create(secrets, client.Id, client.PortalPasswordHash, expires), expires, false);
    }

    internal static bool Strong(string password) =>
        password.Length is >= DevPasswords.MinLength and <= 100 && password.Any(char.IsLetter) && password.Any(char.IsDigit);
}
