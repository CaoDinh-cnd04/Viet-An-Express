using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>Nhân viên Việt An khôi phục đơn đã xóa (12/11/2026): Status 2 → 1, giữ nguyên số bill; bỏ lý do xóa khỏi nhật ký.</summary>
internal sealed record RestoreOrderCommand(string Bill, bool Managed = false) : IRequest<Result>;

internal sealed class RestoreOrderHandler(ShipmentsDbContext db, OrderAccess access, ICurrentUser user, IDeletedOrderLog log, TimeProvider clock)
    : IRequestHandler<RestoreOrderCommand, Result>
{
    public async Task<Result> Handle(RestoreOrderCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId) return Result.Failure(DeletedOrderErrors.StaffOnly);
        var found = await OrderLookup.FindByBillAsync(db, access, c.Bill, ct, managed: c.Managed, deleted: true);
        if (found is null) return Result.Failure(OrderErrors.NotFound(c.Bill));
        var order = await db.LegacyOrders.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == found.Id, ct);
        if (order is null) return Result.Failure(OrderErrors.NotFound(c.Bill));

        order.Status = LegacyOrder.IssuedStatus;
        order.ModifyUser = agentId;
        order.ModifyDate = VietnamTime.Now(clock).Date;
        await db.SaveChangesAsync(ct);
        log.Remove(order.Id);
        return Result.Success();
    }
}
