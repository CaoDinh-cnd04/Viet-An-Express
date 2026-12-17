using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Orders;

/// <summary>
/// Bill book ở Bill Online / phần mềm cũ dưới mã khách chung của sale (vd "==", "=====MAI HUYỀN (HCM)") rồi CMS gán đúng khách
/// ở dbo.Orders lúc khai thác — dbo.MaVanDon vẫn ghi mã chung (đo 02/12/2026: 6143324, 6184595 của khách 290027 nằm dưới 86908).
/// Trả MaVanDon.ID của các bill đó để "Đơn hàng của tôi" / chi tiết / in / xuất / copy của khách thấy được. Chỉ đọc.
/// </summary>
internal interface ICmsAssignedBills
{
    Task<IReadOnlyList<long>> OrderIdsAsync(long customerId, CancellationToken ct);

    /// <summary>Khách CMS đang gán cho từng số bill (dbo.Orders.CustomerID); bill CMS chưa nhập thì không có trong kết quả.</summary>
    Task<IReadOnlyDictionary<long, long>> CustomerIdsAsync(IReadOnlyCollection<long> orderNumbers, CancellationToken ct);
}

internal sealed record CmsBillCustomer(long OrderNumber, long CustomerId);

/// <summary>Chưa có bảng dbo.Orders / lỗi SQL → không có bill nào (như các bộ đọc dbo.Orders khác).</summary>
internal sealed class CmsAssignedBillsReader(ShipmentsDbContext db, ILogger<CmsAssignedBillsReader> logger) : ICmsAssignedBills
{
    public async Task<IReadOnlyList<long>> OrderIdsAsync(long customerId, CancellationToken ct)
    {
        if (customerId <= 0 || !db.Database.IsSqlServer()) return [];
        try
        {
            // Orders lọc theo index IX_Orders_Portal_Customer, MaVanDon tra theo IX_MaVanDon_OrderNumber.
            return await db.Database.SqlQuery<long>($"""
                IF OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL
                    SELECT DISTINCT V.ID AS Value
                    FROM dbo.Orders O
                    JOIN dbo.MaVanDon V ON V.OrderNumber = TRY_CAST(O.OrderNumber AS bigint)
                    WHERE O.CustomerID = {customerId} AND (V.CustomerID IS NULL OR V.CustomerID <> {customerId});
                ELSE
                    SELECT CAST(NULL AS bigint) AS Value WHERE 1 = 0;
                """).ToListAsync(ct);
        }
        catch (Exception e) when (e is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
        {
            logger.LogWarning(e, "Không đọc được bill CMS gán khách {CustomerId} ở dbo.Orders", customerId);
            return [];
        }
    }

    public async Task<IReadOnlyDictionary<long, long>> CustomerIdsAsync(IReadOnlyCollection<long> orderNumbers, CancellationToken ct)
    {
        if (orderNumbers.Count == 0 || !db.Database.IsSqlServer()) return new Dictionary<long, long>();
        var list = string.Join(',', orderNumbers);
        try
        {
            var rows = await db.Database.SqlQuery<CmsBillCustomer>($"""
                IF OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL
                    SELECT CAST(O.OrderNumber AS bigint) AS OrderNumber, CAST(MAX(O.CustomerID) AS bigint) AS CustomerId
                    FROM dbo.Orders O
                    WHERE O.OrderNumber IN (SELECT value FROM STRING_SPLIT({list}, N','))
                    GROUP BY O.OrderNumber;
                ELSE
                    SELECT CAST(0 AS bigint) AS OrderNumber, CAST(0 AS bigint) AS CustomerId WHERE 1 = 0;
                """).ToListAsync(ct);
            return rows.ToDictionary(r => r.OrderNumber, r => r.CustomerId);
        }
        catch (Exception e) when (e is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
        {
            logger.LogWarning(e, "Không đọc được khách CMS gán cho bill {Bills} ở dbo.Orders", list);
            return new Dictionary<long, long>();
        }
    }
}
