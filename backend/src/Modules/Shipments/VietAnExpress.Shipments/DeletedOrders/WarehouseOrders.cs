using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>Bill đã được kho nhận khai thác (có dòng dbo.Orders của CMS) — đơn như vậy không được xóa trên portal.</summary>
internal interface IWarehouseOrders
{
    Task<bool> ReceivedAsync(long orderNumber, CancellationToken cancellationToken);
}

/// <summary>Chỉ đọc dbo.Orders (bảng CMS). Chưa có bảng (laptop / test) hoặc lỗi SQL → coi như kho chưa nhận.</summary>
internal sealed class WarehouseOrdersReader(ShipmentsDbContext db, ILogger<WarehouseOrdersReader> logger) : IWarehouseOrders
{
    public async Task<bool> ReceivedAsync(long orderNumber, CancellationToken cancellationToken)
    {
        var text = orderNumber.ToString(CultureInfo.InvariantCulture);
        try
        {
            var count = await db.Database.SqlQuery<int>($"""
                SELECT CASE WHEN OBJECT_ID(N'dbo.Orders', N'U') IS NULL THEN 0
                    ELSE (SELECT COUNT(*) FROM dbo.Orders WHERE OrderNumber = {text} OR REPLACE(OrderNumber, ' ', '') = {text}) END AS [Value]
                """).ToListAsync(cancellationToken);
            return count.Count > 0 && count[0] > 0;
        }
        catch (Exception e) when (e is SqlException or InvalidOperationException)
        {
            logger.LogWarning(e, "Không đọc được dbo.Orders khi kiểm tra xóa đơn {Bill}", text);
            return false;
        }
    }
}
