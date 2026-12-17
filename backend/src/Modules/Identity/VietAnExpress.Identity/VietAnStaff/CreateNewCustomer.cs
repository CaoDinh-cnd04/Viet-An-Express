using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Auth;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Identity.VietAnStaff;

/// <summary>
/// Khách mới (khách lần đầu gửi, chưa có hồ sơ). <paramref name="Deferred"/> = nút "Tạo khách mới" (08/12/2026): chưa tạo dòng,
/// cấp phiên "khách mới chưa lưu" (<see cref="SessionService.Start"/>) để mở form tạo đơn. Không deferred = web gọi lúc lưu nháp / in /
/// gán lần đầu: tạo dòng dbo.TCustomer (Staff_ID = nhân viên đang làm, CustomerID mới — đúng thứ tự tạo khách) rồi cấp phiên làm thay
/// khách đó như "Chọn khách". In bill thì ghi tên + SĐT người gửi vào hồ sơ khách (FillNewCustomerAsync).
/// </summary>
/// <param name="Phone">SĐT người gửi của đơn sắp lưu: trùng khách đã có thì không tạo dòng (CUSTOMER_EXISTS) — không để lại dòng trống.</param>
internal sealed record CreateNewCustomerCommand(string? RefreshToken, bool Deferred = false, string? Phone = null) : IRequest<Result<AuthSession>>;

internal sealed class CreateNewCustomerHandler(ICustomersApi customers, SessionService sessions, ITokenService tokens, ICurrentUser user)
    : IRequestHandler<CreateNewCustomerCommand, Result<AuthSession>>
{
    public async Task<Result<AuthSession>> Handle(CreateNewCustomerCommand cmd, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId) return VietAnStaffErrors.VietAnOnly;
        var current = string.IsNullOrEmpty(cmd.RefreshToken) ? null : await tokens.ReadRefreshTokenAsync(cmd.RefreshToken);
        if (current?.VietAnUserId != agentId) return AuthErrors.SessionExpired;
        if (await customers.GetVietAnUserAsync(agentId, ct) is not { } agent) return AuthErrors.SessionExpired;
        if (!JwtTokenService.FixedTimeEquals(sessions.VietAnStamp(agent), current.PasswordStamp)) return AuthErrors.SessionExpired;

        if (agent.NewCustomerPausedUntil is not null) return VietAnStaffErrors.NewCustomerPaused;
        if (cmd.Deferred) return sessions.Start(agent, null, current.IsPersistent, current.AuthTime, pendingNewCustomer: true);
        if (!string.IsNullOrWhiteSpace(cmd.Phone) && await customers.FindDuplicateCustomerAsync(0, cmd.Phone, ct) is { } dup)
            return DuplicateCustomerErrors.Exists(dup);
        var id = await customers.CreateNewCustomerAsync(agent.Id, ct);
        if (await customers.GetByIdAsync(id, ct) is not { } customer) return VietAnStaffErrors.CustomerOutOfScope;
        return sessions.Start(agent, customer, current.IsPersistent, current.AuthTime);
    }
}
