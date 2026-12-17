using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Bật / sửa Open API cho khách: hoạt động hay tạm khóa, cấp bill ngay hay chờ duyệt, thỏa thuận đã ký (bắt buộc).</summary>
internal sealed record SaveOpenApiClientCommand(long CustomerId, SaveOpenApiClientRequest Request) : IRequest<Result<OpenApiClientDto>>;

internal sealed class SaveOpenApiClientHandler(
    OpenApiDbContext db, ICustomersApi customers, ICurrentUser user, OpenApiClientStore store, TimeProvider clock)
    : IRequestHandler<SaveOpenApiClientCommand, Result<OpenApiClientDto>>
{
    public async Task<Result<OpenApiClientDto>> Handle(SaveOpenApiClientCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } staffId) return Result.Failure<OpenApiClientDto>(OpenApiErrors.StaffOnly);
        var agreementNo = c.Request.AgreementNo?.Trim();
        if (string.IsNullOrEmpty(agreementNo) || agreementNo.Length > 100 || c.Request.AgreementDate is not { } agreementDate)
            return Result.Failure<OpenApiClientDto>(OpenApiErrors.AgreementRequired);
        if (c.CustomerId is <= 0 or > int.MaxValue || await customers.GetByIdAsync(c.CustomerId, ct) is null)
            return Result.Failure<OpenApiClientDto>(OpenApiErrors.CustomerNotFound);

        var now = clock.GetUtcNow().UtcDateTime;
        var client = await db.Clients.Include(x => x.Credentials).Include(x => x.Ips).FirstOrDefaultAsync(x => x.CustomerId == c.CustomerId, ct);
        if (client is null)
        {
            client = new ApiClient
            {
                CustomerId = (int)c.CustomerId, Account = OpenApiAuthRules.AccountOf((int)c.CustomerId),
                CreatedBy = staffId, CreatedAt = now
            };
            db.Clients.Add(client);
        }
        else
        {
            client.UpdatedBy = staffId;
            client.UpdatedAt = now;
        }
        client.Status = c.Request.Active ? ApiClient.Active : ApiClient.Suspended;
        client.IssueBill = c.Request.IssueBill;
        client.AgreementNo = agreementNo;
        client.AgreementDate = agreementDate;
        await db.SaveChangesAsync(ct);
        store.Invalidate(client.Account);
        return OpenApiAdminMapping.ToDto(client);
    }
}
