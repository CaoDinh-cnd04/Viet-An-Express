using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// Khách tự cấp lại khóa Sandbox (chủ dự án duyệt 17/12/2026) — khóa thật chỉ quản trị cấp ở CRM.
/// CreatedBy / RevokedBy = 0: khách tự cấp ở trang dev. Chỉ khi Sandbox đã được mở (đang có khóa thử).
/// </summary>
internal sealed record RotateDevTestKeyCommand(int ClientId) : IRequest<Result<DevSecretDto>>;

internal sealed class RotateDevTestKeyHandler(OpenApiDbContext db, OpenApiSecrets secrets, OpenApiClientStore store, TimeProvider clock)
    : IRequestHandler<RotateDevTestKeyCommand, Result<DevSecretDto>>
{
    public const int SelfService = 0;

    public async Task<Result<DevSecretDto>> Handle(RotateDevTestKeyCommand c, CancellationToken ct)
    {
        var client = await db.Clients.Include(x => x.Credentials).FirstOrDefaultAsync(x => x.Id == c.ClientId, ct);
        var current = client?.Credentials.Where(k => k.IsTest && k.Status == ApiCredential.Active).ToList();
        if (client is null || current is not { Count: > 0 }) return Result.Failure<DevSecretDto>(DevErrors.EnvClosed);

        var now = clock.GetUtcNow().UtcDateTime;
        var secret = OpenApiSecrets.NewSecret();
        // Thu hồi rồi mới thêm, cùng transaction — index unique có lọc (ClientId, IsTest) WHERE Status = 1 (như IssueOpenApiKey).
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var old in current)
        {
            old.Status = ApiCredential.Revoked;
            old.RevokedBy = SelfService;
            old.RevokedAt = now;
        }
        await db.SaveChangesAsync(ct);
        client.Credentials.Add(new ApiCredential
        {
            SecretCipher = secrets.Encrypt(secret), SecretLast4 = secret[^4..], IsTest = true,
            Status = ApiCredential.Active, CreatedBy = SelfService, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        store.Invalidate(client.Account);
        return new DevSecretDto(client.Account + OpenApiAuthRules.TestSuffix, secret);
    }
}
