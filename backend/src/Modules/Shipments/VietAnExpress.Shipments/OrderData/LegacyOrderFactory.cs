using System.Globalization;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OrderData;

/// <summary>
/// Dựng 1 dòng dbo.MaVanDon từ đơn tạo trên portal. Hàm thuần — có test.
/// Quy ước ghi theo dữ liệu hệ thống cũ đang có: Service = 1, Status = 1 (đơn mới), Dich_Vu dạng "DHL|Singapore",
/// ngày tạo là ngày (giờ Việt Nam). Chuỗi được cắt theo độ dài cột để không lỗi khi ghi.
/// </summary>
internal static class LegacyOrderFactory
{
    private const int NewService = 1;
    private const int NewStatus = 1;

    /// <summary>ID quốc gia Việt Nam trong danh mục nước của hệ thống cũ (SenderCountryID của đơn cũ đều là 231).</summary>
    public const int LegacyVietnamCountryId = 231;

    /// <summary>Nhóm "nhiều loại hàng trong 1 kiện" — khớp MULTI_CATEGORY của frontend.</summary>
    public const string MultiCategory = "Nhiều loại hàng";

    /// <summary>Tên hàng theo nhóm: "Nhiều loại hàng" (hoặc chưa có nhóm) → mô tả khách nhập; nhóm khác → tên nhóm.</summary>
    public static string GoodsName(string? category, string? description)
    {
        var c = category?.Trim() ?? "";
        return c.Length > 0 && c != MultiCategory ? c : description?.Trim() ?? "";
    }

    /// <summary>
    /// Tên hàng của đơn hàng hóa = tên hàng các dòng kiện (khớp goodsName của frontend), bỏ trùng, nối ", ".
    /// Nháp cũ / đơn từ Excel chưa có nhóm theo dòng kiện thì lấy theo khai báo cấp đơn (Goods).
    /// </summary>
    public static string GoodsName(OrderPayload p)
    {
        // Mô tả tổng quan hàng hóa (content) khách khai ở "Thông tin đơn hàng" là tên hàng của đơn
        if (p.Goods.Description.Trim() is { Length: > 0 } content && string.IsNullOrWhiteSpace(p.Goods.Category)) return content;
        var names = p.Packages.Select(x => GoodsName(x.Category, x.Description)).Where(n => n.Length > 0).Distinct().ToList();
        return names.Count > 0 ? string.Join(", ", names) : GoodsName(p.Goods.Category, p.Goods.Description);
    }

    /// <summary>Ten_hang của đơn chứng từ — proc hệ thống cũ lọc DOC bằng <c>Ten_hang = 'Document'</c>.</summary>
    public const string LegacyDocumentGoodsName = "Document";

    /// <summary>Ly_Do_Xuat_Hang của đơn chứng từ hệ thống cũ (form cũ hiện "khác").</summary>
    public const string LegacyDocumentExportReason = "ReasonExport";

    public static LegacyOrder FromPayload(OrderPayload p, LegacyCustomerRef customer, long orderNumber, DateTime todayVn,
        int? consigneeCountryId = null, string? consigneeCountryName = null)
    {
        var isDoc = string.Equals(p.Shipment.Type, "DOC", StringComparison.OrdinalIgnoreCase);
        // Hàng hóa: số kiện = tổng SL các dòng kiện (form không còn ô số kiện riêng); chứng từ: khách khai
        var packageQty = p.Packages.Sum(x => (int)Num(x.Qty));
        var pieces = Math.Max(1, isDoc || packageQty == 0 ? (int)Num(p.Shipment.Pieces) : packageQty);
        // MaVanDon.Trong_Luong = CÂN THỰC tổng như hệ thống cũ (proc Export_CVCK / p_MaVanDon_Copy đọc làm GrossWeight; TL quy đổi
        // hệ thống cũ tự cộng từ MaVanDon_PCS_DIM). Trước 06/11/2026 portal ghi cân tính cước → màn hình cũ hiện "TL thực" = TL quy đổi.
        var weight = isDoc ? Num(p.Shipment.GrossWeight) : GrossWeight(p.Packages, Num(p.Shipment.GrossWeight), p.Service.Carrier, p.Service.Hub);
        var goods = isDoc ? p.Goods.DocContent : GoodsName(p);
        var value = p.Invoice.Items.Sum(i => Num(i.Qty) * Num(i.Price));
        if (value == 0) value = Num(p.Invoice.DeclaredValue);
        var isEuReceiver = EuCountries.IsEuCountry(EuCountries.ReceiverCode(p.Receiver.Country, p.Receiver.CountryCode));

        return new LegacyOrder
        {
            CustomerId = customer.LegacyCustomerId,
            // Khách mới (hồ sơ chưa có tên): tên khách trên đơn theo người gửi, như hồ sơ sẽ được ghi.
            CustomerName = Clip(customer.IsNew || string.IsNullOrWhiteSpace(customer.CompanyName) ? p.Shipper.Company : customer.CompanyName, 250),
            OrderNumber = orderNumber,
            VaBill = null, // như hệ thống cũ (23/10/2026): mã bill = OrderNumber, cột VA_Bill để NULL
            Awb = "",
            // Mã hãng / POD để chuỗi rỗng như đơn Bill Online cũ, KHÔNG để NULL: proc CMS p_Orders_GET_POD chép
            // Sent_Date / POD / Bill_Connect từ Orders sang MaVanDon bằng điều kiện "MVD.Bill_Connect <> T.ConnectAWB OR MVD.POD <> T.BOD"
            // — NULL <> 'x' không bao giờ đúng nên đơn để NULL không bao giờ được cập nhật trạng thái (06/11/2026).
            BillConnect = "",
            Pod = "",

            // Việt An chỉ nhận hàng xuất đi từ Việt Nam: điền ID nước như hệ thống cũ, không để NULL.
            SenderCountryId = LegacyVietnamCountryId,
            SenderName = Clip(p.Shipper.Company, 250),
            SenderAddress = Clip(p.Shipper.Address, 500),
            SenderContactName = Clip(p.Shipper.Contact, 100),
            SenderPhone = Clip(p.Shipper.Tel, 50),
            SenderEmail = Clip(p.Shipper.Email, 150),
            SenderTax = Clip(p.Shipper.TaxId, 100),
            ForwarderShipperName = Clip(p.Shipper.OriginalShipper, 150),

            ConsigneeName = Clip(p.Receiver.Company, 250),
            ConsigneeContactName = Clip(p.Receiver.Contact, 100),
            ConsigneePhone = Clip(p.Receiver.Tel, 50),
            ConsigneeEmail = Clip(p.Receiver.Email, 150) ?? "",
            ConsigneeAddress1 = Clip(p.Receiver.Addr1, 250),
            ConsigneeAddress2 = Clip(p.Receiver.Addr2, 250),
            ConsigneeAddress3 = Clip(p.Receiver.Addr3, 250),
            ConsigneeCity = Clip(p.Receiver.City, 50),
            ConsigneeState = Clip(p.Receiver.State, 50),
            ConsigneePostalCode = Clip(p.Receiver.Postal, 50),
            ConsigneeCountryId = consigneeCountryId,
            // Tên nước theo dbo.Countries khi tra được ("Korea, South") — PM / CMS khớp tên với bảng này.
            ConsigneeCountry = Clip(string.IsNullOrWhiteSpace(consigneeCountryName) ? p.Receiver.Country : consigneeCountryName.Trim(), 50),
                ConsigneeVatTax = Clip(p.Receiver.TaxId, 100),
            ConsigneeIossNo = isEuReceiver ? Clip(p.Receiver.IossNo, 12) : null,
            ConsigneeEoriNo = isEuReceiver ? Clip(p.Receiver.EoriNo, 17) : null,
            // Hệ thống cũ lưu mã điện thoại chỉ gồm chữ số, vd "65", "1".
            ConsigneePhoneCode = Clip(new string(p.Receiver.PhoneCode.Where(char.IsAsciiDigit).ToArray()), 50),

            ServiceName = Clip(ServiceName(p.Service.Hub, p.Service.Carrier), 50),
            // Chứng từ ghi đúng như hệ thống cũ: phần mềm cũ nhận DOC khi Ten_hang = 'Document' (khác chữ là PACK).
            GoodsName = isDoc ? LegacyDocumentGoodsName : Clip(string.IsNullOrWhiteSpace(goods) ? "Goods" : goods, 150),
            Pieces = pieces,
            WeightKg = Round(weight),
            GoodsValue = Round(value),
            Currency = Clip(string.IsNullOrWhiteSpace(p.Invoice.Currency) ? "USD" : p.Invoice.Currency, 50),
            ShippingFee = Num(p.Invoice.ShippingFee),
            // Chứng từ: lý do xuất "khác" như form cũ (giá trị lưu 'ReasonExport'); hàng hóa theo khách chọn.
            ExportReason = isDoc ? LegacyDocumentExportReason : Clip(p.Invoice.ExportType, 150),
            CustomerBill = Clip(p.Service.Reference, 50),

            Service = NewService,
            Status = NewStatus,
            CreateDate = todayVn.Date,
            ModifyDate = todayVn.Date,
            CreateUser = 0,
            ModifyUser = 0,
            CustomerStaffId = 0
        };
    }

    public const string DefaultPackType = "CARTON";

    /// <summary>
    /// Dòng kiện (dbo.MaVanDon_PCS_DIM) cho vận đơn <paramref name="orderId"/>: cân / quy đổi / cân tính cước ghi theo 1 kiện như hệ thống cũ
    /// (đã làm tròn từng kiện theo hãng), kích thước làm tròn lên cm. Chứng từ không ghi kiện (form chứng từ không có chi tiết kiện).
    /// </summary>
    public static List<LegacyPackageLine> PackageLines(OrderPayload p, int orderId)
    {
        if (string.Equals(p.Shipment.Type, "DOC", StringComparison.OrdinalIgnoreCase)) return [];
        var rule = ShippingRules.Rule(p.Service.Carrier, p.Service.Hub);
        return p.Packages
            .Select(k => (Part: k, Qty: (int)Num(k.Qty), L: Num(k.Length), W: Num(k.Width), H: Num(k.Height), Kg: Num(k.Weight)))
            // Cân / kích thước không bắt buộc (12/11/2026): kiện chỉ có số lượng vẫn ghi dòng (cân, kích thước 0). 13/11/2026 sửa — trước
            // bỏ dòng không cân / kích thước nên nháp "1 kiện · 0 kg" mất chi tiết kiện, In báo thiếu "Chi tiết kiện hàng".
            .Where(k => k.Qty > 0)
            .Select(k =>
            {
                var volumePerPiece = ShippingRules.Volume(k.L, k.W, k.H, rule);
                var lineVolumetric = ShippingRules.LineVolume(k.Qty, volumePerPiece, rule);
                var lineChargeable = ShippingRules.LineWeight(k.Qty, k.Kg, volumePerPiece, rule);
                return new LegacyPackageLine
                {
                    OrderId = orderId,
                    Quantity = k.Qty,
                    PackType = Clip(PackTypeCode(k.Part), 50) ?? DefaultPackType,
                    LengthCm = (int)Math.Ceiling(ShippingRules.Dimension(k.L, rule)),
                    WidthCm = (int)Math.Ceiling(ShippingRules.Dimension(k.W, rule)),
                    HeightCm = (int)Math.Ceiling(ShippingRules.Dimension(k.H, rule)),
                    WeightKg = Round(k.Kg),
                    VolumetricKg = Round(lineVolumetric / k.Qty),
                    ChargeableKg = Round(lineChargeable / k.Qty)
                };
            })
            .ToList();
    }

    /// <summary>Mã loại bao bì ghi vào MaVanDon_PCS_DIM.Loai: mã từ Excel, hoặc đổi từ lựa chọn trên form.</summary>
    public static string PackTypeCode(OrderPayload.PackagePart part) =>
        !string.IsNullOrWhiteSpace(part.Type) ? part.Type.Trim().ToUpperInvariant()
        : part.Packaging.Trim() switch
        {
            "" => DefaultPackType,
            "Thùng carton" => "CARTON",
            "Bao / túi" => "BAG",
            "Pallet" => "PALLET",
            "Kiện gỗ" => "WOODEN CASE",
            var other => other.ToUpperInvariant()
        };

    /// <summary>Dòng hàng invoice (dbo.MaVanDon_ChiTietHang) cho vận đơn <paramref name="orderId"/>.</summary>
    public static List<LegacyInvoiceLine> InvoiceLines(OrderPayload p, int orderId)
    {
        var currency = Clip(string.IsNullOrWhiteSpace(p.Invoice.Currency) ? "USD" : p.Invoice.Currency, 150);
        return p.Invoice.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.DescEn))
            .Select(i =>
            {
                var qty = Num(i.Qty);
                var price = Num(i.Price);
                return new LegacyInvoiceLine
                {
                    OrderId = orderId,
                    DescriptionEn = Clip(i.DescEn, 500),
                    DescriptionVi = Clip(i.DescVi, 500),
                    Quantity = qty,
                    Unit = Clip(string.IsNullOrWhiteSpace(i.Unit) ? "PCS" : i.Unit, 50),
                    UnitPrice = price,
                    Amount = Round(qty * price),
                    HsCode = Clip(i.Hs, 500),
                    Manufacturer = Clip(i.Manufacturer, 999),
                    Origin = Clip(i.Origin, 300),
                    Currency = currency,
                    Package = PackageNumber(i.Package)
                };
            })
            .ToList();
    }

    /// <summary>Kiện số mấy của dòng hàng: "2" → 2; trống / không phải số nguyên dương → null (invoice chung).</summary>
    public static int? PackageNumber(string? value) =>
        int.TryParse(value?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    /// <summary>"DHL - Singapore" → "DHL|Singapore" (định dạng cột Dich_Vu của hệ thống cũ).</summary>
    public static string ServiceName(string hub, string carrier)
    {
        var source = string.IsNullOrWhiteSpace(hub) ? carrier : hub;
        var parts = source.Split(" - ", 2, StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? $"{parts[0]}|{parts[1]}" : source.Trim();
    }

    /// <summary>Tổng cân tính cước từng kiện, rồi làm tròn tổng theo hãng/dịch vụ; không có kiện thì lấy cân tổng khai báo.</summary>
    /// <summary>
    /// Cân thực tổng ghi MaVanDon.Trong_Luong: cộng SL × cân 1 kiện của các dòng kiện; không có dòng kiện → cân khách khai.
    /// Kiện không khai cân (chỉ có kích thước) → cân tính cước, để đơn vẫn có cân (đơn đủ điều kiện in cần cân &gt; 0). Hàm thuần — có test.
    /// </summary>
    public static decimal GrossWeight(IReadOnlyCollection<OrderPayload.PackagePart> packages, decimal grossWeight, string? carrier = null, string? hub = null)
    {
        if (packages.Count == 0) return grossWeight;
        var actual = packages.Sum(p => Num(p.Qty) * Num(p.Weight));
        return actual > 0 ? actual : ChargeableWeight(packages, grossWeight, carrier, hub);
    }

    public static decimal ChargeableWeight(IReadOnlyCollection<OrderPayload.PackagePart> packages, decimal grossWeight, string? carrier = null, string? hub = null)
    {
        if (packages.Count == 0) return grossWeight;
        var rule = ShippingRules.Rule(carrier, hub);
        var chargeable = packages.Sum(p => ShippingRules.LineWeight((int)Num(p.Qty), Num(p.Weight),
            ShippingRules.Volume(Num(p.Length), Num(p.Width), Num(p.Height), rule), rule));
        return chargeable > 0 ? ShippingRules.ShipmentWeight(chargeable, rule) : grossWeight;
    }

    private static decimal Num(string? value) =>
        decimal.TryParse(value?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : 0;

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string? Clip(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length <= max ? v : v[..max];
    }
}
