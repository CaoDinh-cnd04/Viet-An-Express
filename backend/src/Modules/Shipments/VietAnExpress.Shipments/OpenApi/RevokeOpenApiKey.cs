using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Thu hồi 1 khóa — hết hiệu lực ngay (xóa đệm).</summary>
internal sealed record RevokeOpenApiKeyCommand(long CustomerId, int CredentialId) : IRequest<Result>;

internal sealed class RevokeOpenApiKeyHandler(OpenApiDbContext db, ICurrentUser user, OpenApiClientStore store, TimeProvider clock)
    : IRequestHandler<RevokeOpenApiKeyCommand, Result>
{
    public async Task<Result> Handle(RevokeOpenApiKeyCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } staffId) return Result.Failure(OpenApiErrors.StaffOnly);
        var client = await db.Clients.Include(x => x.Credentials).FirstOrDefaultAsync(x => x.CustomerId == c.CustomerId, ct);
        var key = client?.Credentials.FirstOrDefault(k => k.Id == c.CredentialId);
        if (client is null || key is null) return Result.Failure(OpenApiErrors.CredentialNotFound);
        if (key.Status == ApiCredential.Active)
        {
            key.Status = ApiCredential.Revoked;
            key.RevokedBy = staffId;
            key.RevokedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
        store.Invalidate(client.Account);
        return Result.Success();
    }
}
