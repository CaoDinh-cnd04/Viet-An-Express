using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Pod;

/// <summary>
/// Ghi cột POD (dbo.Orders.BOD) + dbo.Order_TrackingDetail.Detail (HTML hành trình CS gõ ở CMS) của bill theo dbo.Orders.OrderID (bill trùng số: dòng mới nhất).
/// Đọc + ghi trong 1 transaction, khóa dòng (UPDLOCK) để không đè lúc CS đang lưu ở CMS. false = không có bill / lỗi SQL (đã ghi log).
/// </summary>
internal sealed class PodTrackingDetailWriter(ShipmentsDbContext db, ILogger<PodTrackingDetailWriter> logger)
{
    /// <param name="bod">Cột POD của CMS (dbo.Orders.BOD): giá trị hiện tại (trống = null) → giá trị mới (null = để trống).</param>
    public async Task<bool> UpdateAsync(string bill, Func<string?, string> change, Func<string?, string?> bod, CancellationToken ct)
    {
        if (!db.Database.IsSqlServer()) return false;
        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                var orderId = (await db.Database.SqlQuery<int>($"""
                    SELECT TOP 1 OrderID AS [Value] FROM dbo.Orders WHERE REPLACE(OrderNumber, ' ', '') = {bill} ORDER BY OrderDate DESC, OrderID DESC
                    """).ToListAsync(ct)).Cast<int?>().FirstOrDefault();
                if (orderId is null) return false;
                var current = await db.Database.SqlQuery<string>($"""
                    SELECT ISNULL(Detail, N'') AS [Value] FROM dbo.Order_TrackingDetail WITH (UPDLOCK, HOLDLOCK) WHERE OrderID = {orderId}
                    """).ToListAsync(ct);
                var oldBod = (await db.Database.SqlQuery<string>($"""
                    SELECT ISNULL(BOD, N'') AS [Value] FROM dbo.Orders WITH (UPDLOCK, HOLDLOCK) WHERE OrderID = {orderId}
                    """).ToListAsync(ct)).FirstOrDefault() is { Length: > 0 } b ? b : null;
                var newBod = bod(oldBod);
                if (newBod != oldBod)
                    await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Orders SET BOD = {newBod} WHERE OrderID = {orderId}", ct);
                var next = change(current.FirstOrDefault());
                if (current.Count > 0)
                    await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.Order_TrackingDetail SET Detail = {next} WHERE OrderID = {orderId}", ct);
                else if (next.Length > 0)
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Order_TrackingDetail (OrderID, Detail) VALUES ({orderId}, {next})", ct);
                await tx.CommitAsync(ct);
                return true;
            });
        }
        catch (Microsoft.Data.SqlClient.SqlException e)
        {
            logger.LogWarning(e, "Không ghi được dbo.Order_TrackingDetail cho bill {Bill}", bill);
            return false;
        }
    }
}
