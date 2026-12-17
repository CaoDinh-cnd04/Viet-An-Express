using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Cấu hình Open API của khách; null = chưa bật.</summary>
internal sealed record GetOpenApiClientQuery(long CustomerId) : IRequest<Result<OpenApiClientDto?>>;

internal sealed class GetOpenApiClientHandler(OpenApiDbContext db) : IRequestHandler<GetOpenApiClientQuery, Result<OpenApiClientDto?>>
{
    public async Task<Result<OpenApiClientDto?>> Handle(GetOpenApiClientQuery q, CancellationToken ct)
    {
        var client = await db.Clients.AsNoTracking().Include(c => c.Credentials).Include(c => c.Ips)
            .FirstOrDefaultAsync(c => c.CustomerId == q.CustomerId, ct);
        return client is null ? null : OpenApiAdminMapping.ToDto(client);
    }
}
