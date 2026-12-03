using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Persistence;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Catalog;

/// <summary>
/// Invoice của khách đang làm để chép lại (02/12/2026): <paramref name="Q"/> tìm theo mã bill / AWB / tên người nhận,
/// "Xem thêm invoice cũ hơn" tăng <paramref name="Limit"/> tới <see cref="MaxLimit"/>.
/// </summary>
internal sealed record GetRecentInvoicesQuery(int? Limit, string? Q = null) : IRequest<IReadOnlyList<RecentInvoiceDto>>
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 200;

    public int EffectiveLimit => Math.Clamp(Limit ?? DefaultLimit, 1, MaxLimit);

    public string Term => (Q ?? "").Trim() is var t && t.Length > SearchInvoicesQuery.MaxLength ? t[..SearchInvoicesQuery.MaxLength] : t;
}

/// <summary>
/// Bill portal (dbo.MaVanDon) trong phạm vi khách / tài khoản con, gộp thêm bill phần mềm cũ (dbo.Orders) của khách — chỉ tài khoản chính
/// và nhân viên làm thay (bill cũ không ghi tài khoản con nào tạo). Mới nhất trước, không giới hạn thời gian.
/// </summary>
internal sealed class GetRecentInvoicesHandler(ShipmentsDbContext db, OrderAccess access, ILegacyCmsInvoices legacy)
    : IRequestHandler<GetRecentInvoicesQuery, IReadOnlyList<RecentInvoiceDto>>
{
    public async Task<IReadOnlyList<RecentInvoiceDto>> Handle(GetRecentInvoicesQuery q, CancellationToken ct)
    {
        var scope = await access.ScopeAsync(ct);
        var orders = access.Apply(db.LegacyOrders.AsNoTracking(), scope);
        var term = q.Term;
        if (term.Length > 0)
        {
            long? number = long.TryParse(term, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
            orders = orders.Where(o => (number != null && o.OrderNumber == number) || o.BillConnect == term || o.ConsigneeName!.Contains(term));
        }

        var portal = await PortalAsync(orders, q.EffectiveLimit, ct);
        var cms = scope.StaffId is null && scope.CustomerId > 0
            ? await legacy.FindAsync(term, [scope.CustomerId], q.EffectiveLimit, LegacyInvoiceFilter.Customer, ct)
            : [];
        return cms.Count == 0
            ? [.. portal.Select(x => x.Invoice)]
            : [.. InvoiceSearch.Merge(portal, cms, q.EffectiveLimit).Select(x => x.Invoice)];
    }

    private async Task<IReadOnlyList<DatedInvoice>> PortalAsync(IQueryable<LegacyOrder> orders, int take, CancellationToken ct)
    {
        // Các đơn gần nhất có khai dòng hàng.
        var headers = await orders
            .Where(o => db.LegacyInvoiceLines.Any(l => l.OrderId != null && l.OrderId == o.Id))
            .OrderByDescending(o => o.Id)
            .Take(take)
            .Select(LegacyOrderProjections.InvoiceHeader)
            .ToListAsync(ct);
        if (headers.Count == 0) return [];

        var byId = headers.ToDictionary(o => o.Id);
        var orderIds = headers.Select(o => (int)o.Id).ToList(); // ID ở bảng chi tiết là int.
        var lines = await db.LegacyInvoiceLines.AsNoTracking()
            .Where(l => l.OrderId != null && orderIds.Contains(l.OrderId.Value))
            .OrderByDescending(l => l.OrderId).ThenBy(l => l.Id)
            .ToListAsync(ct);

        var dates = headers.GroupBy(LegacyOrderView.BillOf).ToDictionary(g => g.Key, g => g.First().CreateDate);
        return [.. ProductLibrary.Recent(
                lines.Where(l => byId.ContainsKey(l.OrderId!.Value)).Select(l => new CustomerInvoiceLine(l, byId[l.OrderId!.Value])), take)
            .Select(i => new DatedInvoice(null, dates.GetValueOrDefault(i.Bill), i))];
    }
}
