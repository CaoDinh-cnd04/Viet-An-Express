using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Khách xóa 1 IP khỏi danh sách được phép. Xóa hết = mọi IP được gọi.</summary>
internal sealed record RemoveDevIpCommand(int ClientId, string? Cidr) : IRequest<Result>;

internal sealed class RemoveDevIpHandler(OpenApiDbContext db, OpenApiClientStore store) : IRequestHandler<RemoveDevIpCommand, Result>
{
    public async Task<Result> Handle(RemoveDevIpCommand c, CancellationToken ct)
    {
        var client = await db.Clients.Include(x => x.Ips).FirstOrDefaultAsync(x => x.Id == c.ClientId, ct);
        var ip = client?.Ips.FirstOrDefault(i => string.Equals(i.Cidr, c.Cidr?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (client is null || ip is null) return Result.Failure(DevErrors.NotFound);
        db.ClientIps.Remove(ip);
        await db.SaveChangesAsync(ct);
        store.Invalidate(client.Account);
        return Result.Success();
    }
}
