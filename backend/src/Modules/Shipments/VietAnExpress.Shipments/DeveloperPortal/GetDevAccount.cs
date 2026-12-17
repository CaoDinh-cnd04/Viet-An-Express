using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Thông tin tài khoản trang dev: cấu hình, 2 môi trường (mở khi có khóa đang dùng), lịch sử khóa (4 ký tự cuối), IP.</summary>
internal sealed record GetDevAccountQuery(int ClientId) : IRequest<Result<DevAccountDto>>;

internal sealed class GetDevAccountHandler(OpenApiDbContext db, ICustomersApi customers) : IRequestHandler<GetDevAccountQuery, Result<DevAccountDto>>
{
    public async Task<Result<DevAccountDto>> Handle(GetDevAccountQuery q, CancellationToken ct)
    {
        var c = await db.Clients.AsNoTracking().Include(x => x.Credentials).Include(x => x.Ips).FirstOrDefaultAsync(x => x.Id == q.ClientId, ct);
        if (c is null) return Result.Failure<DevAccountDto>(DevErrors.NotFound);
        var customer = await customers.GetByIdAsync(c.CustomerId, ct);

        DevEnvDto Env(bool isTest)
        {
            var keys = c.Credentials.Where(k => k.IsTest == isTest).OrderByDescending(k => k.Id)
                .Select(k => new DevCredentialDto(k.Id, k.SecretLast4, k.Status == ApiCredential.Active, k.CreatedAt, k.RevokedAt, k.LastUsedAt)).ToList();
            return new DevEnvDto(keys.Any(k => k.Active), c.Account + (isTest ? OpenApiAuthRules.TestSuffix : ""), keys);
        }

        return new DevAccountDto(
            c.Account, customer?.CompanyName ?? "", customer?.Code ?? "", c.Status == ApiClient.Active, c.IssueBill, c.RatePerMinute,
            c.AgreementNo, c.AgreementDate, c.PortalMustChange, Env(true), Env(false),
            [.. c.Ips.OrderBy(i => i.Cidr).Select(i => new DevIpDto(i.Cidr, i.Note, i.CreatedAt))]);
    }
}
