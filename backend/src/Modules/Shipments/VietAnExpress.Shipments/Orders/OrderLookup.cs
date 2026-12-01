using Microsoft.EntityFrameworkCore;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Orders;

/// <summary>Tìm 1 vận đơn của khách (chi tiết đơn, hành trình).</summary>
internal static class OrderLookup
{
    /// <summary>Tìm theo số VA hoặc mã hãng, trong phạm vi khách của người dùng.</summary>
    /// <param name="deleted">true = tìm trong đơn đã xóa (mục "Đơn đã xóa").</param>
    public static async Task<LegacyOrder?> FindByBillAsync(ShipmentsDbContext db, OrderAccess access, string bill, CancellationToken ct, bool eventsOnly = false, bool managed = false, bool deleted = false)
    {
        var code = bill.Trim();
        var number = VaBillCode.Number(code);
        var scope = await access.ScopeAsync(managed, ct);
        var query = access.WithinHistory(access.Apply(OrderSource.Of(db, deleted).AsNoTracking(), scope), scope);
        // Mã hãng không phải số không được khớp nhầm tất cả dòng OrderNumber NULL.
        query = number is { } parsed
            ? query.Where(o => o.OrderNumber == parsed || o.BillConnect == code)
            : query.Where(o => o.BillConnect == code);
        query = query.OrderByDescending(o => o.Id);
        if (eventsOnly) query = query.Select(LegacyOrderProjections.Events);
        return await query.FirstOrDefaultAsync(ct);
    }
}
