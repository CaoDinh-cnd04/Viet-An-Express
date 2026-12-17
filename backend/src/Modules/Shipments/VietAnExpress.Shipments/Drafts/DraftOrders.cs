using System.Globalization;
using System.Text.Json;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.Drafts;

/// <summary>
/// Đơn chưa in nằm luôn trong dbo.MaVanDon với Status = 0, chưa có số bill (OrderNumber NULL; VA_Bill NULL như hệ thống cũ).
/// Kiện / dòng hàng ghi vào MaVanDon_PCS_DIM / MaVanDon_ChiTietHang như đơn đã in. Chỉ lưu thông tin có cột trong các bảng này.
/// Lớp này chỉ gồm hàm thuần (dựng dòng, kiểm tra đủ thông tin, map DTO); đọc / ghi DB ở <see cref="DraftStore"/>.
/// </summary>
internal static class DraftOrders
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Dựng dòng MaVanDon chưa in từ form. Hàm thuần — có test.</summary>
    public static LegacyOrder Build(OrderPayload p, LegacyCustomerRef customer, DateTime todayVn, int? consigneeCountryId,
        string? consigneeCountryName = null)
    {
        var order = LegacyOrderFactory.FromPayload(p, customer, orderNumber: 0, todayVn, consigneeCountryId, consigneeCountryName);
        order.OrderNumber = null;
        // VA_Bill để NULL như hệ thống cũ (23/10/2026) — không lưu được chi nhánh; mở lại nháp mặc định TP.HCM.
        order.VaBill = null;
        order.Status = LegacyOrder.DraftStatus;
        // Hàng hóa chưa khai hàng: không ghi chữ mặc định "Goods" để mở lại nháp vẫn trống.
        // Chứng từ giữ "Document": bảng không có cột loại hàng, mở lại / In (và phần mềm cũ) nhận đơn chứng từ qua Ten_hang
        // (để NULL thì thành hàng hóa và bị bắt khai invoice).
        var isDoc = string.Equals(p.Shipment.Type, "DOC", StringComparison.OrdinalIgnoreCase);
        if (!isDoc && string.IsNullOrWhiteSpace(LegacyOrderFactory.GoodsName(p))) order.GoodsName = null;
        return order;
    }

    /// <summary>
    /// "Sẵn sàng in" (ready) khi nút In cấp bill được: dùng đúng kiểm tra của In (<see cref="PrintReadiness"/>) — 08/12/2026, trước kiểm tra
    /// riêng lỏng hơn (không xét thành phố, tỉnh / bang Mỹ…) nên bảng ghi "Sẵn sàng in" mà bấm In báo thiếu. Còn lại là "nháp". Hàm thuần — có test.
    /// </summary>
    public static bool IsReady(LegacyOrder o, IReadOnlyList<LegacyPackageLine>? packages = null, IReadOnlyList<LegacyInvoiceLine>? items = null) =>
        PrintReadiness.Missing(OrderCopy.FromLegacy(o, packages ?? [], items ?? [])).Count == 0;

    public static DraftDto ToDto(LegacyOrder o, IReadOnlyList<LegacyPackageLine> packages, IReadOnlyList<LegacyInvoiceLine> items)
    {
        var weight = (o.WeightKg ?? 0).ToString("0.##", CultureInfo.InvariantCulture);
        var payload = OrderCopy.FromLegacy(o, packages, items);
        return new DraftDto(
            o.Id.ToString(CultureInfo.InvariantCulture),
            PrintReadiness.Missing(payload).Count == 0 ? DraftInput.StatusReady : DraftInput.StatusDraft,
            o.ConsigneeName ?? "", o.ConsigneeCountry ?? "", o.ServiceName?.Replace("|", " - ") ?? "",
            VaBillCode.BranchOfPrefix(o.VaBill) ?? "", o.CustomerBill ?? "",
            $"{o.Pieces ?? 0} kiện · {weight} kg", o.GoodsName ?? "",
            (o.ModifyDate ?? o.CreateDate)?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "",
            JsonSerializer.SerializeToElement(payload, Json),
            CreatedByVietAn: o.CreateUser > 0);
    }
}
