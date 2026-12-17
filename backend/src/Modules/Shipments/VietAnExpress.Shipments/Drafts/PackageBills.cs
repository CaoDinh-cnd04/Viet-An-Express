using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.Drafts;

/// <summary>1 kiện thành 1 bill: dòng kiện (SL 1) + các dòng hàng của riêng kiện đó.</summary>
internal sealed record PackageBill(LegacyPackageLine Package, IReadOnlyList<LegacyInvoiceLine> Items);

/// <summary>
/// Tuyến mỗi kiện 1 bill (05/12/2026): đơn N kiện lúc in &amp; cấp bill tách thành N vận đơn. Danh sách hub khớp
/// PER_PACKAGE_INVOICE_HUBS của web (shared/config/domain.ts). Hàm thuần — có test.
/// </summary>
internal static class PackageBills
{
    /// <summary>Số bill tối đa tách từ 1 đơn — bằng số đơn tối đa 1 lần in (GET /orders/print).</summary>
    public const int Max = 100;

    /// <summary>Dạng cột MaVanDon.Dich_Vu: "Hãng|Hub".</summary>
    private static readonly HashSet<string> Services = new(StringComparer.OrdinalIgnoreCase)
    {
        "Chuyên tuyến|AU_AuPost", "Chuyên tuyến|EU", "Chuyên tuyến|Canada", "Chuyên tuyến|UK"
    };

    public static bool Applies(string? serviceName) => serviceName is not null && Services.Contains(serviceName.Trim());

    /// <summary>Đơn phải tách: hàng hóa, tuyến mỗi kiện 1 bill, từ 2 kiện.</summary>
    public static bool Needed(LegacyOrder order, IReadOnlyList<LegacyPackageLine> packages) =>
        Applies(order.ServiceName) && !LegacyOrderView.IsDocument(order.GoodsName)
        && (packages.Count > 0 ? packages.Sum(p => p.Quantity) : order.Pieces ?? 1) > 1;

    /// <summary>Lý do chưa tách được (báo cho khách); null = tách được. Đơn chưa khai invoice vẫn tách.</summary>
    public static string? Problem(IReadOnlyList<LegacyPackageLine> packages, IReadOnlyList<LegacyInvoiceLine> items)
    {
        var count = packages.Sum(p => p.Quantity);
        if (count == 0) return "Tuyến này mỗi kiện 1 bill — mở đơn, khai chi tiết từng kiện hàng rồi bấm In";
        if (count > Max) return $"Tuyến này mỗi kiện 1 bill — mỗi đơn tối đa {Max} kiện";
        if (items.Count == 0) return null;
        var declared = items.Select(i => i.Package ?? 0).ToHashSet();
        return declared.SetEquals(Enumerable.Range(1, count))
            ? null
            : "Tuyến này mỗi kiện 1 bill — mở đơn, khai invoice đủ cho từng kiện rồi bấm In";
    }

    /// <summary>Tách dòng kiện theo số lượng; kiện thứ n nhận các dòng hàng có số kiện n. Số kiện trên dòng hàng bỏ trống (mỗi bill 1 invoice).</summary>
    public static IReadOnlyList<PackageBill> Split(IReadOnlyList<LegacyPackageLine> packages, IReadOnlyList<LegacyInvoiceLine> items) =>
        [.. packages.SelectMany(p => Enumerable.Repeat(p, p.Quantity)).Select((p, index) => new PackageBill(
            new LegacyPackageLine
            {
                Quantity = 1, PackType = p.PackType, LengthCm = p.LengthCm, WidthCm = p.WidthCm, HeightCm = p.HeightCm,
                WeightKg = p.WeightKg, VolumetricKg = p.VolumetricKg, ChargeableKg = p.ChargeableKg
            },
            [.. items.Where(i => i.Package == index + 1).Select(i => new LegacyInvoiceLine
            {
                DescriptionEn = i.DescriptionEn, DescriptionVi = i.DescriptionVi, Quantity = i.Quantity, Unit = i.Unit, UnitPrice = i.UnitPrice,
                Amount = i.Amount, HsCode = i.HsCode, Manufacturer = i.Manufacturer, Origin = i.Origin, Currency = i.Currency,
                GrossWeight = i.GrossWeight, NetWeight = i.NetWeight
            })]))];

    /// <summary>Ghi số kiện, cân, giá trị của riêng 1 kiện vào vận đơn. Phí vận chuyển khách khai chỉ ở bill đầu (không nhân lên theo số bill).</summary>
    public static void Apply(LegacyOrder order, PackageBill bill, int index, int count)
    {
        order.Pieces = 1;
        order.WeightKg = bill.Package.WeightKg > 0 ? bill.Package.WeightKg : bill.Package.ChargeableKg ?? 0;
        order.GoodsValue = bill.Items.Count > 0
            ? bill.Items.Sum(i => i.Amount ?? 0)
            : decimal.Round((order.GoodsValue ?? 0) / count, 2, MidpointRounding.AwayFromZero);
        if (index > 0) order.ShippingFee = 0;
    }
}
