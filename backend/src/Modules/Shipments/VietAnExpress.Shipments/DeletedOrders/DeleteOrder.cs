using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>
/// Nhân viên Việt An xóa đơn chưa đi tạo sai (12/11/2026): MaVanDon.Status 1 → 2 (dòng vẫn ở database), ModifyUser / ModifyDate = người / ngày xóa,
/// lý do vào <see cref="IDeletedOrderLog"/>. <paramref name="Managed"/> = trang Đơn các khách hàng (phạm vi khách phụ trách), không thì khách đang làm thay.
/// </summary>
internal sealed record DeleteOrderCommand(string Bill, string? Reason, bool Managed = false) : IRequest<Result>;

internal sealed class DeleteOrderHandler(
    ShipmentsDbContext db, OrderAccess access, ICurrentUser user, IWarehouseOrders warehouse, IDeletedOrderLog log, TimeProvider clock)
    : IRequestHandler<DeleteOrderCommand, Result>
{
    public async Task<Result> Handle(DeleteOrderCommand c, CancellationToken ct)
    {
        if (user.VietAnUserId is not { } agentId) return Result.Failure(DeletedOrderErrors.StaffOnly);
        var reason = DeletedOrderRules.Reason(c.Reason);
        if (reason.IsFailure) return Result.Failure(reason.Error);

        var found = await OrderLookup.FindByBillAsync(db, access, c.Bill, ct, managed: c.Managed);
        if (found is null) return Result.Failure(OrderErrors.NotFound(c.Bill));
        var order = await db.LegacyOrders.FirstOrDefaultAsync(o => o.Id == found.Id, ct);
        if (order is null) return Result.Failure(OrderErrors.NotFound(c.Bill));
        if (!DeletedOrderRules.IsWaiting(order)) return Result.Failure(DeletedOrderErrors.AlreadySent);
        if (order.OrderNumber is { } number && await warehouse.ReceivedAsync(number, ct)) return Result.Failure(DeletedOrderErrors.InWarehouse);

        var now = VietnamTime.Now(clock);
        order.Status = LegacyOrder.DeletedStatus;
        order.ModifyUser = agentId;
        order.ModifyDate = now.Date;
        await db.SaveChangesAsync(ct);
        log.Record(order.Id, new DeletedOrderEntry(reason.Value, agentId, user.UserName, now));
        return Result.Success();
    }
}
