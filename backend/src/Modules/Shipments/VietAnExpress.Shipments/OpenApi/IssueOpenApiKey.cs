using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Cấp khóa mới (thật hoặc thử): thu hồi khóa cùng loại đang hoạt động trong cùng 1 lần lưu. Secret chỉ trả 1 lần.</summary>
internal sealed record IssueOpenApiKeyCommand(long CustomerId, bool IsTest) : IRequest<Result<IssuedOpenApiKeyDto>>;

internal sealed class IssueOpenApiKeyHandler(
    OpenApiDbContext db, OpenApiSecrets secrets, ICurrentUser user, OpenApiClientStore store, TimeProvider clock)
    : IRequestHandler<IssueOpenApiKeyCommand, Result<IssuedOpenApiKeyDto>>
{
    public async Task<Result<IssuedOpenApiKeyDto>> Handle(IssueOpenApiKeyCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } staffId) return Result.Failure<IssuedOpenApiKeyDto>(OpenApiErrors.StaffOnly);
        if (!secrets.Enabled) return Result.Failure<IssuedOpenApiKeyDto>(OpenApiErrors.NotConfigured);
        var client = await db.Clients.Include(x => x.Credentials).FirstOrDefaultAsync(x => x.CustomerId == c.CustomerId, ct);
        if (client is null) return Result.Failure<IssuedOpenApiKeyDto>(OpenApiErrors.NotEnabled);

        var now = clock.GetUtcNow().UtcDateTime;
        var secret = OpenApiSecrets.NewSecret();
        // Thu hồi rồi mới thêm, 2 lần lưu trong 1 transaction: index unique có lọc (ClientId, IsTest) WHERE Status = 1 kiểm từng câu lệnh.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var old in client.Credentials.Where(k => k.Status == ApiCredential.Active && k.IsTest == c.IsTest))
        {
            old.Status = ApiCredential.Revoked;
            old.RevokedBy = staffId;
            old.RevokedAt = now;
        }
        await db.SaveChangesAsync(ct);
        client.Credentials.Add(new ApiCredential
        {
            SecretCipher = secrets.Encrypt(secret), SecretLast4 = secret[^4..], IsTest = c.IsTest,
            Status = ApiCredential.Active, CreatedBy = staffId, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        store.Invalidate(client.Account);
        return new IssuedOpenApiKeyDto(client.Account + (c.IsTest ? OpenApiAuthRules.TestSuffix : ""), secret, secret[^4..], c.IsTest);
    }
}
