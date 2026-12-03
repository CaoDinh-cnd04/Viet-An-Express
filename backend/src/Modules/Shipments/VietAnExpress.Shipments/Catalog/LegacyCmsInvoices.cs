using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Catalog;

/// <summary>
/// Invoice của bill book ở phần mềm cũ / CMS (dbo.Orders + dbo.Order_ChiTietHang) — bill này không có dòng dbo.MaVanDon,
/// nên "Chép invoice từ đơn cũ" của nhân viên Việt An (20/11/2026) đọc thêm 2 bảng này. Chỉ đọc.
/// </summary>
internal interface ILegacyCmsInvoices
{
    /// <summary>Bill theo <paramref name="filter"/>: số bill / AWB = <paramref name="term"/> hoặc của các khách <paramref name="customerIds"/>, mới nhất trước.</summary>
    Task<IReadOnlyList<DatedInvoice>> FindAsync(string term, IReadOnlyCollection<long> customerIds, int take, LegacyInvoiceFilter filter, CancellationToken ct);
}

/// <summary>
/// Term = mã bill / AWB hoặc khách khớp tên; Customers = mọi bill của <c>customerIds</c>; All = mọi bill (quản trị / CS duyệt);
/// Customer = bill của 1 khách (hộp invoice cũ của khách), có chữ tìm thì khớp mã bill / AWB / tên người nhận.
/// </summary>
internal enum LegacyInvoiceFilter { Term, Customers, All, Customer }

/// <summary>Invoice kèm khách và ngày (để gộp bill portal + bill phần mềm cũ, mới nhất trước).</summary>
internal sealed record DatedInvoice(long? CustomerId, DateTime? Date, RecentInvoiceDto Invoice);

/// <summary>Chưa có bảng / lỗi SQL → không có dòng nào (như sổ địa chỉ đọc dbo.Orders).</summary>
internal sealed class LegacyCmsInvoicesReader(ShipmentsDbContext db, ILogger<LegacyCmsInvoicesReader> logger) : ILegacyCmsInvoices
{
    public async Task<IReadOnlyList<DatedInvoice>> FindAsync(string term, IReadOnlyCollection<long> customerIds, int take, LegacyInvoiceFilter filter,
        CancellationToken ct)
    {
        if (take <= 0 || !db.Database.IsSqlServer()) return [];
        try
        {
            var headers = await db.Database.SqlQuery<LegacyCmsInvoiceHeader>(HeaderSql(term,
                    [.. customerIds.Take(filter == LegacyInvoiceFilter.Term ? SearchInvoicesQuery.MaxCustomers : SearchInvoicesQuery.MaxScopeCustomers)], take, filter))
                .ToListAsync(ct);
            if (headers.Count == 0) return [];
            var lines = await db.Database.SqlQuery<LegacyCmsInvoiceLine>(LinesSql([.. headers.Select(h => h.OrderId)])).ToListAsync(ct);
            var byOrder = lines.ToLookup(l => l.OrderId);
            return [.. headers.Select(h => new DatedInvoice(h.CustomerId, h.OrderDate, InvoiceSearch.ToInvoice(
                h.Bill?.Trim() ?? "", h.Cnee, h.OrderDate, h.Currency, [.. byOrder[h.OrderId].Select(l => l.ToLine())])))];
        }
        catch (Exception e) when (e is Microsoft.Data.SqlClient.SqlException or InvalidOperationException)
        {
            logger.LogWarning(e, "Không đọc được invoice ở dbo.Orders / dbo.Order_ChiTietHang");
            return [];
        }
    }

    /// <summary>
    /// IN (@p…) dựng theo số khách để dùng được index CustomerID; câu có IF nên EF chạy nguyên văn.
    /// Duyệt không chữ tìm (Customers / All) xếp theo OrderID — mới nhất trước mà không phải sắp cả bảng theo ngày.
    /// </summary>
    private static FormattableString HeaderSql(string term, long[] customerIds, int take, LegacyInvoiceFilter filter)
    {
        var ids = customerIds.Length == 0 ? "NULL" : string.Join(", ", customerIds.Select((_, i) => $"{{{i + 2}}}"));
        var where = filter switch
        {
            LegacyInvoiceFilter.All => "O.CustomerID > 0",
            LegacyInvoiceFilter.Customers => $"O.CustomerID IN ({ids})",
            LegacyInvoiceFilter.Customer when term.Length > 0 =>
                $"O.CustomerID IN ({ids}) AND (O.OrderNumber = {{1}} OR O.ConnectAWB = {{1}} OR O.CONSIGNEE_Name LIKE N'%' + {{1}} + N'%')",
            LegacyInvoiceFilter.Customer => $"O.CustomerID IN ({ids})",
            _ => $"(O.OrderNumber = {{1}} OR O.ConnectAWB = {{1}} OR O.CustomerID IN ({ids}))"
        };
        var order = filter is LegacyInvoiceFilter.Term or LegacyInvoiceFilter.Customer ? "O.OrderDate DESC, O.OrderID DESC" : "O.OrderID DESC";
        var sql = $$"""
            IF OBJECT_ID(N'dbo.Orders', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.Order_ChiTietHang', N'U') IS NOT NULL
                SELECT TOP ({0}) O.OrderID AS OrderId, O.OrderNumber AS Bill, CAST(O.CustomerID AS bigint) AS CustomerId,
                       O.CONSIGNEE_Name AS Cnee, O.OrderDate AS OrderDate, O.Tien_Te AS Currency
                FROM dbo.Orders O
                WHERE EXISTS (SELECT 1 FROM dbo.Order_ChiTietHang L WHERE L.OrderID = O.OrderID)
                  AND {{where}}
                ORDER BY {{order}};
            ELSE
                SELECT CAST(NULL AS int) AS OrderId, CAST(NULL AS nvarchar(50)) AS Bill, CAST(NULL AS bigint) AS CustomerId,
                       CAST(NULL AS nvarchar(200)) AS Cnee, CAST(NULL AS datetime) AS OrderDate, CAST(NULL AS nvarchar(50)) AS Currency
                WHERE 1 = 0;
            """;
        return FormattableStringFactory.Create(sql, [take, term, .. customerIds.Select(id => (object)id)]);
    }

    private static FormattableString LinesSql(int[] orderIds) => FormattableStringFactory.Create($$"""
        SELECT ID AS Id, OrderID AS OrderId, Ten_Hang AS DescriptionEn, Ten_Hang_VN AS DescriptionVi, HS_Code AS HsCode,
               Don_Vi_Tinh AS Unit, Don_Gia AS UnitPrice, NSX AS Manufacturer, Nuoc_SX AS Origin, Loai_Tien AS Currency
        FROM dbo.Order_ChiTietHang
        WHERE OrderID IN ({{string.Join(", ", orderIds.Select((_, i) => $"{{{i}}}"))}})
        ORDER BY OrderID, ID
        """, [.. orderIds.Select(id => (object)id)]);
}

internal sealed class LegacyCmsInvoiceHeader
{
    public int OrderId { get; set; }
    public string? Bill { get; set; }
    public long? CustomerId { get; set; }
    public string? Cnee { get; set; }
    public DateTime? OrderDate { get; set; }
    public string? Currency { get; set; }
}

internal sealed class LegacyCmsInvoiceLine
{
    public long Id { get; set; }
    public int OrderId { get; set; }
    public string? DescriptionEn { get; set; }
    public string? DescriptionVi { get; set; }
    public string? HsCode { get; set; }
    public string? Unit { get; set; }
    public decimal? UnitPrice { get; set; }
    public string? Manufacturer { get; set; }
    public string? Origin { get; set; }
    public string? Currency { get; set; }

    public LegacyInvoiceLine ToLine() => new()
    {
        Id = Id, OrderId = OrderId, DescriptionEn = DescriptionEn, DescriptionVi = DescriptionVi, HsCode = HsCode, Unit = Unit,
        UnitPrice = UnitPrice, Manufacturer = Manufacturer, Origin = Origin, Currency = Currency
    };
}
