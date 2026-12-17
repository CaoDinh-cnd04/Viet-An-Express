using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>Loại khách để gán cho khách mới — chỉ nhân viên Việt An.</summary>
internal sealed record ListCustomerTypesQuery : IRequest<Result<IReadOnlyList<CustomerTypeOption>>>;

internal sealed class ListCustomerTypesHandler(ICustomersApi customers, ICurrentUser user)
    : IRequestHandler<ListCustomerTypesQuery, Result<IReadOnlyList<CustomerTypeOption>>>
{
    public async Task<Result<IReadOnlyList<CustomerTypeOption>>> Handle(ListCustomerTypesQuery q, CancellationToken ct) =>
        user.VietAnUserId is null ? VietAnStaffErrors.VietAnOnly : (await customers.GetCustomerTypesAsync(ct)).ToList();
}
