using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Orders;

/// <param name="Managed">true = tìm trong đơn mọi khách nhân viên Việt An phụ trách (/vietan/orders/{bill}), kèm mã / tên khách.</param>
/// <param name="Deleted">true = đơn đã xóa (xem đơn ở mục "Đơn đã xóa"), kèm ngày / người / lý do xóa.</param>
internal sealed record GetOrderQuery(string Bill, bool Managed = false, bool Deleted = false) : IRequest<Result<OrderDto>>;

internal sealed class GetOrderHandler(ShipmentsDbContext db, OrderAccess access, TimeProvider clock, DeletedOrders.DeletedOrderInfo? deletedInfo = null)
    : IRequestHandler<GetOrderQuery, Result<OrderDto>>
{
    public async Task<Result<OrderDto>> Handle(GetOrderQuery q, CancellationToken ct)
    {
        var order = await OrderLookup.FindByBillAsync(db, access, q.Bill, ct, managed: q.Managed, deleted: q.Deleted);
        if (order is null) return OrderErrors.NotFound(q.Bill);

        // Kiện + dòng hàng invoice nằm ở 2 bảng chi tiết, nối theo MaVanDon.ID (cột int).
        var id = order.Id is > 0 and <= int.MaxValue ? (int)order.Id : 0;
        var packages = await db.LegacyPackageLines.AsNoTracking().Where(p => p.OrderId == id).OrderBy(p => p.Id).ToListAsync(ct);
        var items = await db.LegacyInvoiceLines.AsNoTracking().Where(i => i.OrderId == id).OrderBy(i => i.Id).ToListAsync(ct);
        var dto = LegacyOrderView.ToDetailDto(order, VietnamTime.ToVietnam(clock.GetUtcNow()).Date, packages, items);
        var row = (await access.WithCustomersAsync(await access.ScopeAsync(q.Managed, ct), [(order, dto)], ct))[0];
        return q.Deleted && deletedInfo is not null ? (await deletedInfo.AttachAsync([(order, row)], ct))[0] : row;
    }
}
