using Microsoft.EntityFrameworkCore;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Mã dịch vụ in dưới số bill (bill A4, nhãn A6) — chạy ĐÚNG câu của proc cấp số / in bill hệ thống cũ (18/11/2026, người dùng: lấy theo
/// database, không tự khớp để khỏi lệch hệ thống cũ):
/// <c>MaVanDon.Dich_Vu LIKE TGroupBaseCode.Name + '|' + TBaseCode.Name</c> (nhóm ParentID = 21) → <c>TBaseCode.Option2</c>; so chữ theo
/// collation của database như proc cũ. Không có mã → không có trong kết quả, bản in dùng <c>REPLACE(Dich_Vu, '|', ' - ')</c> như proc cũ
/// (<see cref="OrderPrintModel.ServiceText"/>). Thiếu 2 bảng danh mục / không phải SQL Server → rỗng.
/// </summary>
internal static class LegacyServiceCodeReader
{
    public static async Task<IReadOnlyDictionary<long, string>> LoadAsync(ShipmentsDbContext db, IReadOnlyCollection<LegacyOrder> orders, CancellationToken ct)
    {
        var result = new Dictionary<long, string>();
        if (orders.Count == 0 || !db.Database.IsSqlServer()) return result;
        var list = string.Join(',', orders.Select(o => o.Id).Distinct());
        var rows = await db.Database.SqlQuery<ServiceCodeRow>($"""
            IF OBJECT_ID(N'dbo.TGroupBaseCode', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.TBaseCode', N'U') IS NOT NULL
                SELECT CAST(o.ID AS bigint) AS Id, MAX(B.Option2) AS Code
                FROM dbo.MaVanDon o
                JOIN dbo.TGroupBaseCode GB ON GB.ParentID = 21 AND o.Dich_Vu LIKE GB.Name + '|%'
                JOIN dbo.TBaseCode B ON B.GroupID = GB.GroupID AND o.Dich_Vu LIKE GB.Name + '|' + B.Name
                WHERE o.ID IN (SELECT CAST(value AS bigint) FROM STRING_SPLIT({list}, ',')) AND B.Option2 IS NOT NULL
                GROUP BY o.ID;
            ELSE
                SELECT CAST(NULL AS bigint) AS Id, CAST(NULL AS nvarchar(150)) AS Code WHERE 1 = 0;
            """).ToListAsync(ct);
        foreach (var r in rows)
            if (r.Id is { } id && !string.IsNullOrWhiteSpace(r.Code)) result[id] = r.Code.Trim();
        return result;
    }
}

internal sealed class ServiceCodeRow
{
    public long? Id { get; set; }
    public string? Code { get; set; }
}
