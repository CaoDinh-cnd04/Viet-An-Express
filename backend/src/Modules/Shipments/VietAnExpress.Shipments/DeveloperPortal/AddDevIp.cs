using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Khách thêm IP / dải IP được phép gọi API (áp dụng cả Sandbox và thật). Tối đa 20 dòng; trùng thì cập nhật ghi chú.</summary>
internal sealed record AddDevIpCommand(int ClientId, DevIpRequest Body) : IRequest<Result>;

internal sealed class AddDevIpHandler(OpenApiDbContext db, OpenApiClientStore store, TimeProvider clock) : IRequestHandler<AddDevIpCommand, Result>
{
    public const int MaxIps = 20;

    public async Task<Result> Handle(AddDevIpCommand c, CancellationToken ct)
    {
        var cidr = (c.Body.Cidr ?? "").Trim();
        if (cidr.Length is 0 or > 43 || !OpenApiAuthRules.CidrValid(cidr)) return Result.Failure(DevErrors.IpInvalid);
        var note = c.Body.Note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 100)] : null;

        var client = await db.Clients.Include(x => x.Ips).FirstOrDefaultAsync(x => x.Id == c.ClientId, ct);
        if (client is null) return Result.Failure(DevErrors.NotFound);
        if (client.Ips.FirstOrDefault(i => string.Equals(i.Cidr, cidr, StringComparison.OrdinalIgnoreCase)) is { } existing)
            existing.Note = note;
        else if (client.Ips.Count >= MaxIps) return Result.Failure(DevErrors.IpLimit);
        else client.Ips.Add(new ApiClientIp { Cidr = cidr, Note = note, CreatedAt = clock.GetUtcNow().UtcDateTime });
        await db.SaveChangesAsync(ct);
        store.Invalidate(client.Account);
        return Result.Success();
    }
}
