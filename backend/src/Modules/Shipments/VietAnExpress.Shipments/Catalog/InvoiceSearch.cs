using System.Globalization;
using VietAnExpress.Shipments.OrderData;

namespace VietAnExpress.Shipments.Catalog;

/// <summary>Phần thuần của tìm invoice cũ theo mã bill / tên khách (<see cref="SearchInvoicesHandler"/>) — có test.</summary>
internal static class InvoiceSearch
{
    /// <summary>Dựng invoice từ dòng hàng (bill phần mềm cũ không có <see cref="LegacyOrder"/>).</summary>
    public static RecentInvoiceDto ToInvoice(string bill, string? cnee, DateTime? date, string? currency, IReadOnlyList<LegacyInvoiceLine> lines) =>
        new(bill, cnee?.Trim() ?? "", date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "",
            lines.Select(l => l.Currency?.Trim()).FirstOrDefault(c => c is { Length: > 0 }) ?? (currency?.Trim() is { Length: > 0 } c ? c : "USD"),
            [.. lines.OrderBy(l => l.Id).Where(l => !string.IsNullOrWhiteSpace(l.DescriptionEn) || !string.IsNullOrWhiteSpace(l.DescriptionVi))
                .Select(ProductLibrary.ToDto)]);

    /// <summary>
    /// Gộp bill portal (dbo.MaVanDon) với bill phần mềm cũ (dbo.Orders): cùng số bill thì lấy bản portal; bỏ bill không còn mặt hàng;
    /// mới nhất trước, tối đa <paramref name="max"/>.
    /// </summary>
    public static IReadOnlyList<DatedInvoice> Merge(IEnumerable<DatedInvoice> portal, IEnumerable<DatedInvoice> legacy, int max) =>
        [.. portal.Concat(legacy)
            .Where(x => x.Invoice.Items.Count > 0)
            .DistinctBy(x => x.Invoice.Bill.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Date ?? DateTime.MinValue)
            .Take(max)];
}
