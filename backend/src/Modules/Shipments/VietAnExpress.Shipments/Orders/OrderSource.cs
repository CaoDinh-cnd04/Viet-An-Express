using Microsoft.EntityFrameworkCore;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Orders;

/// <summary>Bảng vận đơn để đọc: đơn đang có (query filter mặc định) hoặc đơn đã xóa (Status 2, mục "Đơn đã xóa" — 12/11/2026).</summary>
internal static class OrderSource
{
    public static IQueryable<LegacyOrder> Of(ShipmentsDbContext db, bool deleted) =>
        deleted ? db.LegacyOrders.IgnoreQueryFilters().Where(LegacyOrder.IsDeleted) : db.LegacyOrders;

    /// <summary>Đơn đã cấp bill, kể cả đã xóa — copy đơn tạo đơn mới dùng được cho cả 2.</summary>
    public static IQueryable<LegacyOrder> ActiveOrDeleted(ShipmentsDbContext db) =>
        db.LegacyOrders.IgnoreQueryFilters().Where(o => o.OrderNumber != null && o.Status != LegacyOrder.DraftStatus);
}
