using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Catalog;

/// <summary>Tìm invoice cũ để chép theo mã bill hoặc tên / mã khách — chỉ nhân viên Việt An (20/11/2026).</summary>
internal sealed record SearchInvoicesQuery(string Q) : IRequest<IReadOnlyList<RecentInvoiceDto>>
{
    public const int MinLength = 2;
    public const int MaxLength = 100;
    public const int MaxResults = 20;

    /// <summary>Số khách tối đa khớp tên (như thẻ tìm "kh" của trang Tất cả đơn hàng).</summary>
    public const int MaxCustomers = 200;
}

/// <summary>
/// Phạm vi như trang Tất cả đơn hàng: sale chỉ bill của khách mình phụ trách, quản trị / CS mọi khách. Tìm ở bill portal (dbo.MaVanDon)
/// và bill phần mềm cũ / CMS (dbo.Orders + dbo.Order_ChiTietHang); kết quả kèm "mã — tên khách". Khách hàng → không có kết quả.
/// </summary>
internal sealed class SearchInvoicesHandler(
    ShipmentsDbContext db, OrderAccess access, ICurrentUser user, ICustomersApi customers, ILegacyCmsInvoices legacy)
    : IRequestHandler<SearchInvoicesQuery, IReadOnlyList<RecentInvoiceDto>>
{
    public async Task<IReadOnlyList<RecentInvoiceDto>> Handle(SearchInvoicesQuery q, CancellationToken ct)
    {
        var term = q.Q.Trim();
        if (user.VietAnUserId is null || term.Length < SearchInvoicesQuery.MinLength) return [];
        if (term.Length > SearchInvoicesQuery.MaxLength) term = term[..SearchInvoicesQuery.MaxLength];

        var scope = await access.ScopeAsync(managed: true, ct);
        if (!scope.AllCustomers && scope.CustomerIds is null) return []; // nhân viên đã khóa
        bool InScope(long? id) => id is { } v && (scope.AllCustomers || scope.CustomerIds!.Contains(v));

        var customerIds = (await customers.SearchCustomersAsync(term, null, SearchInvoicesQuery.MaxCustomers, ct))
            .Select(c => c.Id).Where(id => InScope(id)).ToList();
        var portal = await PortalAsync(scope, term, customerIds, ct);
        var cms = (await legacy.FindAsync(term, customerIds, SearchInvoicesQuery.MaxResults, ct)).Where(x => InScope(x.CustomerId));
        var found = InvoiceSearch.Merge(portal, cms, SearchInvoicesQuery.MaxResults);

        var labels = (await customers.GetByIdsAsync([.. found.Select(x => x.CustomerId).OfType<long>().Distinct()], ct))
            .ToDictionary(c => c.Id, c => string.IsNullOrWhiteSpace(c.Code) ? c.CompanyName : $"{c.Code} — {c.CompanyName}");
        return [.. found.Select(x => x.Invoice with { Customer = x.CustomerId is { } id ? labels.GetValueOrDefault(id) : null })];
    }

    private async Task<IReadOnlyList<DatedInvoice>> PortalAsync(OrderScope scope, string term, List<long> customerIds, CancellationToken ct)
    {
        long? number = long.TryParse(term, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
        var headers = await access.Apply(db.LegacyOrders.AsNoTracking(), scope)
            .Where(o => (number != null && o.OrderNumber == number) || o.BillConnect == term || customerIds.Contains(o.CustomerId!.Value))
            .Where(o => db.LegacyInvoiceLines.Any(l => l.OrderId != null && l.OrderId == o.Id))
            .OrderByDescending(o => o.Id)
            .Take(SearchInvoicesQuery.MaxResults)
            .Select(o => new LegacyOrder
            {
                Id = o.Id, OrderNumber = o.OrderNumber, ConsigneeName = o.ConsigneeName, CreateDate = o.CreateDate, Currency = o.Currency,
                CustomerId = o.CustomerId
            })
            .ToListAsync(ct);
        if (headers.Count == 0) return [];

        var orderIds = headers.Select(o => (int)o.Id).ToList();
        var lines = (await db.LegacyInvoiceLines.AsNoTracking()
            .Where(l => l.OrderId != null && orderIds.Contains(l.OrderId.Value))
            .ToListAsync(ct)).ToLookup(l => l.OrderId!.Value);
        return [.. headers.Select(o => new DatedInvoice(o.CustomerId, o.CreateDate,
            InvoiceSearch.ToInvoice(LegacyOrderView.BillOf(o), o.ConsigneeName, o.CreateDate, o.Currency, [.. lines[(int)o.Id]])))];
    }
}
