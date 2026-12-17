using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Sale / CS / quản trị gán loại khách (TCustomer.CustomerTypeID) cho khách mới lúc tạo bill — mỗi khách chỉ 1 lần,
/// muốn sửa thì CS sửa trong CMS (04/12/2026).
/// </summary>
internal sealed record AssignCustomerTypeCommand(long CustomerId, int TypeId) : IRequest<Result>;

internal sealed class AssignCustomerTypeHandler(ICustomersApi customers, ICurrentUser user)
    : IRequestHandler<AssignCustomerTypeCommand, Result>
{
    public async Task<Result> Handle(AssignCustomerTypeCommand cmd, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId || await customers.GetVietAnUserAsync(agentId, ct) is not { } agent) return VietAnStaffErrors.VietAnOnly;
        if (await customers.CustomerInScopeAsync(agent, cmd.CustomerId, ct) is null) return VietAnStaffErrors.CustomerOutOfScope;
        return await customers.SetNewCustomerTypeAsync(cmd.CustomerId, cmd.TypeId, agent.Id, ct)
            ? Result.Success()
            : VietAnStaffErrors.AssignTypeFailed;
    }
}
