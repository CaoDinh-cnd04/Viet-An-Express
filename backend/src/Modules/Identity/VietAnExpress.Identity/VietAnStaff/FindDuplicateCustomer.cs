using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Khách mới: số điện thoại người gửi vừa nhập đã có ở khách nào chưa (20/11/2026 — chỉ xét SĐT, không xét tên). Cùng hàm kiểm tra
/// lúc lưu nháp / in bill (<see cref="ICustomersApi.FindDuplicateCustomerAsync"/>), để form báo ngay dưới ô Điện thoại.
/// Tìm trên mọi khách; khách sale khác phụ trách có <see cref="ActableCustomerDto.OutOfScope"/>. Không trùng → null.
/// </summary>
internal sealed record FindDuplicateCustomerQuery(string? Phone) : IRequest<Result<ActableCustomerDto?>>;

internal sealed class FindDuplicateCustomerHandler(ICustomersApi customers, ICurrentUser user)
    : IRequestHandler<FindDuplicateCustomerQuery, Result<ActableCustomerDto?>>
{
    public async Task<Result<ActableCustomerDto?>> Handle(FindDuplicateCustomerQuery q, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId) return VietAnStaffErrors.VietAnOnly;
        if (await customers.GetVietAnUserAsync(agentId, ct) is not { } agent) return VietAnStaffErrors.VietAnOnly;
        if (await customers.FindDuplicateCustomerAsync(user.CustomerId ?? 0, q.Phone, ct) is not { } dup) return (ActableCustomerDto?)null;

        var c = dup.Customer;
        var outOfScope = !agent.ViewAllCustomers && !await customers.IsCustomerOfStaffAsync(c.Id, agent.Id, ct);
        return new ActableCustomerDto(c.Id, c.Code, c.CompanyName, c.Phone, c.Address, c.LoginUserName, c.IsNew,
            ManagerName: dup.ManagerName, OutOfScope: outOfScope);
    }
}
