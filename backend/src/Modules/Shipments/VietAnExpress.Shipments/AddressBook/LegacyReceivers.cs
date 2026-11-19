using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.AddressBook;

/// <summary>
/// Người nhận ở bill hệ thống cũ (dbo.Orders) — bill nhân viên Việt An book thẳng ở phần mềm cũ không có dòng dbo.MaVanDon,
/// nên sổ địa chỉ / gợi ý người nhận phải đọc thêm bảng này (11/11/2026: sale / CS làm thay khách không thấy người nhận đã gửi).
/// </summary>
internal interface ILegacyReceivers
{
    /// <summary>Người nhận của khách, tên công ty chứa <paramref name="q"/> (trống = tất cả), mới nhất trước, tối đa <paramref name="take"/> bill.</summary>
    Task<IReadOnlyList<RecentReceiverDto>> FindAsync(long customerId, string q, int take, CancellationToken ct);
}

/// <summary>Chỉ đọc dbo.Orders + dbo.Countries (portal không ghi). Chưa có bảng / lỗi SQL → không có dòng nào.</summary>
internal sealed class LegacyReceiversReader(ShipmentsDbContext db, ILogger<LegacyReceiversReader> logger) : ILegacyReceivers
{
    public async Task<IReadOnlyList<RecentReceiverDto>> FindAsync(long customerId, string q, int take, CancellationToken ct)
    {
        if (customerId <= 0 || take <= 0 || !db.Database.IsSqlServer()) return [];
        List<LegacyReceiverRow> rows;
        try
        {
            // Câu lệnh có IF nên EF chạy nguyên văn; CHARINDEX thay LIKE để ký tự % _ khách gõ không thành ký tự đại diện.
            rows = await db.Database.SqlQuery<LegacyReceiverRow>($"""
                IF OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.Countries', N'U') IS NOT NULL
                    SELECT TOP ({take}) O.CONSIGNEE_Name AS Company, O.CONSIGNEE_ATT AS Contact, O.CONSIGNEE_PHONE AS Phone,
                           C.CountryPhone AS PhoneCode, O.CONSIGNEE_EmailAddress AS Email, O.CONSIGNEE_VAT_Tax AS TaxId,
                           C.CountryName AS Country, O.CONSIGNEE_CITY AS City, O.CONSIGNEE_STATE AS State, O.CONSIGNEE_PostCode AS PostalCode,
                           O.CONSIGNEE_Address1 AS Address1, O.CONSIGNEE_Address2 AS Address2, O.CONSIGNEE_Address3 AS Address3,
                           O.OrderDate AS OrderDate
                    FROM dbo.Orders O
                    LEFT JOIN dbo.Countries C ON C.CountryID = O.CountryID
                    WHERE O.CustomerID = {customerId} AND O.CONSIGNEE_Name IS NOT NULL AND LTRIM(RTRIM(O.CONSIGNEE_Name)) <> N''
                      AND ({q} = N'' OR CHARINDEX({q}, O.CONSIGNEE_Name) > 0)
                    ORDER BY O.OrderDate DESC, O.OrderID DESC;
                ELSE
                    SELECT CAST(NULL AS nvarchar(200)) AS Company, CAST(NULL AS nvarchar(200)) AS Contact, CAST(NULL AS nvarchar(100)) AS Phone,
                           CAST(NULL AS nvarchar(20)) AS PhoneCode, CAST(NULL AS nvarchar(200)) AS Email, CAST(NULL AS nvarchar(100)) AS TaxId,
                           CAST(NULL AS nvarchar(200)) AS Country, CAST(NULL AS nvarchar(100)) AS City, CAST(NULL AS nvarchar(100)) AS State,
                           CAST(NULL AS nvarchar(100)) AS PostalCode, CAST(NULL AS nvarchar(200)) AS Address1, CAST(NULL AS nvarchar(200)) AS Address2,
                           CAST(NULL AS nvarchar(200)) AS Address3, CAST(NULL AS datetime) AS OrderDate
                    WHERE 1 = 0;
                """).ToListAsync(ct);
        }
        catch (Exception e) when (e is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
        {
            logger.LogWarning(e, "Không đọc được người nhận ở dbo.Orders");
            return [];
        }
        return [.. rows.Where(r => !string.IsNullOrWhiteSpace(r.Company)).Select(r => new RecentReceiverDto(
            r.Company!, r.Contact, r.Phone, r.PhoneCode, r.Email, r.TaxId, r.Country, r.City, r.State, r.PostalCode,
            r.Address1, r.Address2, r.Address3, null, null, r.OrderDate is { } d ? DateOnly.FromDateTime(d) : null))];
    }
}

internal sealed class LegacyReceiverRow
{
    public string? Company { get; set; }
    public string? Contact { get; set; }
    public string? Phone { get; set; }
    public string? PhoneCode { get; set; }
    public string? Email { get; set; }
    public string? TaxId { get; set; }
    public string? Country { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Address1 { get; set; }
    public string? Address2 { get; set; }
    public string? Address3 { get; set; }
    public DateTime? OrderDate { get; set; }
}
