using System.Globalization;
using System.Net;
using QRCoder;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Bill A4 theo mẫu hệ thống cũ (VietAnExpress - Bill Online.pdf): A4 ngang, mỗi đơn 2 trang —
/// trang 1: liên 1 (người gửi lưu) + điều khoản dịch vụ; trang 2: liên 2 (bưu cục gốc) + liên 3 (bưu cục phát);
/// tiếp theo là shipping mark dán lên từng kiện. 10/11/2026 đã bỏ shipping mark khỏi bill; 11/11/2026 người dùng cho in kèm lại,
/// giao diện y như mục Shipping mark (<see cref="LabelA6"/>, bố cục giấy A4: 2 nhãn A5 / tờ A4 ngang), xem trên màn hình cũng đúng tờ A4 như in — CSS nhãn bọc trong khung
/// <c>.bill-marks</c> (<see cref="LabelA6.InBillCss"/>) để không lẫn CSS bill.
/// </summary>
internal static class BillA4
{
    public const decimal VolumeDivisor = 5000m;

    private enum Slip { Shipper = 1, Origin = 2, Destination = 3 }

    /// <param name="shipperCopy">false = bỏ tờ liên 1 (liên người gửi + điều khoản), chỉ in liên 2-3 + shipping mark (In hàng loạt, 11/11/2026).</param>
    /// <param name="marks">false = không in kèm shipping mark (In hàng loạt, ô "Chỉ liên 2-3", 12/11/2026).</param>
    public static string Render(OrderPrintModel m, CompanyInfo c, DateTime printedAt, bool shipperCopy = true, bool marks = true) => $"""
        {(shipperCopy ? $"<section class=\"page sheet\">{SlipHtml(m, c, Slip.Shipper, printedAt)}{Terms(c)}</section>" : "")}
        <section class="page sheet">{SlipHtml(m, c, Slip.Origin, printedAt)}{SlipHtml(m, c, Slip.Destination, printedAt)}</section>
        {(marks ? $"<div class=\"bill-marks\">{MarkSheets(m, c, printedAt)}</div>" : "")}
        """;

    /// <summary>Chỉ phần shipping mark in kèm (2 nhãn / tờ A4 ngang) — trang in theo từng đơn khi chọn Shipping mark mà bill không kèm mark (14/11/2026).</summary>
    public static string MarksOnly(OrderPrintModel m, CompanyInfo c, DateTime printedAt) =>
        $"<div class=\"bill-marks\">{MarkSheets(m, c, printedAt)}</div>";

    /// <summary>Shipping mark in kèm: 2 nhãn / tờ A4 ngang (.mark-sheet) — xem trên màn hình và in ra như nhau. Tờ lẻ cuối: nhãn nửa trái (cắt đôi tờ).</summary>
    private static string MarkSheets(OrderPrintModel m, CompanyInfo c, DateTime printedAt) =>
        string.Concat(LabelA6.Marks(m, c, printedAt).Chunk(2).Select(pair => $"<div class=\"mark-sheet\">{string.Concat(pair)}</div>"));

    /// <summary>
    /// Cân / kích thước từng kiện theo thứ tự (mở rộng dòng kiện theo số lượng).
    /// Đơn không có chi tiết kiện (hệ thống cũ) → <paramref name="pieces"/> kiện trống số liệu.
    /// </summary>
    public static IReadOnlyList<PrintPackage?> PieceList(IReadOnlyList<PrintPackage> packages, int pieces) =>
        packages.Count > 0
            ? packages.SelectMany(p => Enumerable.Repeat<PrintPackage?>(p with { Qty = 1, StoredVolumeKg = p.Qty > 0 ? p.StoredVolumeKg / p.Qty : null }, p.Qty)).ToList()
            : Enumerable.Repeat<PrintPackage?>(null, Math.Max(1, pieces)).ToList();

    /// <summary>
    /// Cân in trên shipping mark: cân của kiện; đơn không có dòng kiện (chứng từ, đơn hệ thống cũ) → cân đơn chia đều số kiện
    /// (trước đây in 0.00kg).
    /// </summary>
    public static decimal PieceWeight(OrderPrintModel m, PrintPackage? piece, int total) =>
        piece?.WeightKg ?? Math.Round((m.Order.WeightKg ?? 0) / Math.Max(1, total), 2);

    /// <summary>Tên nước tiếng Anh → mã ISO 2 ký tự (vd "Singapore" → "SG"); không nhận ra thì trả tên viết hoa.</summary>
    public static string CountryCode(string? country)
    {
        var name = (country ?? "").Trim();
        if (name.Length == 2) return name.ToUpperInvariant();
        return CountryCodes.Value.TryGetValue(name, out var code) ? code : name.ToUpperInvariant();
    }

    private static readonly Lazy<Dictionary<string, string>> CountryCodes = new(() =>
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Vietnam"] = "VN", ["Viet Nam"] = "VN", ["USA"] = "US", ["United States of America"] = "US",
            ["UK"] = "GB", ["England"] = "GB", ["South Korea"] = "KR", ["Korea"] = "KR", ["Korea, South"] = "KR", ["Korea, North"] = "KP", ["Taiwan"] = "TW"
        };
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            try
            {
                var region = new RegionInfo(culture.Name);
                if (region.TwoLetterISORegionName.Length == 2) map.TryAdd(region.EnglishName, region.TwoLetterISORegionName);
            }
            catch (ArgumentException) { }
        }
        return map;
    });

    /// <summary>Số điện thoại người nhận kèm mã nước, vd ("65", "65 453778") → "+65 65 453778". Số đã có "+" thì giữ nguyên.</summary>
    public static string PhoneWithCode(string? code, string? phone)
    {
        var p = phone?.Trim() ?? "";
        var digits = new string((code ?? "").Where(char.IsAsciiDigit).ToArray());
        if (p.Length == 0 || digits.Length == 0 || p.StartsWith('+')) return p;
        return $"+{digits} {p}";
    }

    /// <summary>Địa chỉ người gửi tách 2 dòng: theo xuống dòng nếu có, không thì cắt ở dấu phẩy gần giữa khi quá dài.</summary>
    public static (string Line1, string Line2) SplitAddress(string? address, int maxLine = 48)
    {
        var a = (address ?? "").Trim();
        var byLine = a.Split('\n', 2, StringSplitOptions.TrimEntries);
        if (byLine.Length == 2) return (byLine[0], byLine[1].Replace('\n', ' '));
        if (a.Length <= maxLine) return (a, "");
        var cut = a.LastIndexOf(',', Math.Min(a.Length - 1, maxLine));
        if (cut <= 0) cut = a.LastIndexOf(' ', maxLine);
        return cut <= 0 ? (a, "") : (a[..cut].Trim(), a[(cut + 1)..].Trim());
    }

    // ---------------- 1 liên ----------------

    /// <summary>
    /// Đơn của hệ thống cũ: CS hay ghi địa chỉ người gửi vào cột <c>SenderEmail</c> (không phải email — không có "@").
    /// Đơn như vậy in đúng thứ tự dòng của bill cũ để cột nào ra đúng chỗ đó. Hàm thuần — có test.
    /// </summary>
    internal static bool LegacySenderLayout(LegacyOrder o) =>
        !string.IsNullOrWhiteSpace(o.SenderEmail) && !o.SenderEmail.Contains('@');

    /// <summary>
    /// 6 dòng mục người gửi, thứ tự như bill hệ thống cũ (11/11/2026 người dùng chọn, cho mọi đơn): tên · địa chỉ (1 dòng, dài thì xuống
    /// tối đa 2 dòng) · nước + postal code · người liên hệ · điện thoại · email. Đơn hệ thống cũ (<see cref="LegacySenderLayout"/>) CS hay ghi
    /// địa chỉ vào cột Email — dòng cuối cho xuống 2 dòng. Trống thì để dòng kẻ trống.
    /// </summary>
    internal static string SenderLines(OrderPrintModel m, bool newCustomerNote = false)
    {
        var o = m.Order;
        var country = $"<div class=\"ln split\"><span>{m.SenderCountryText}</span><span class=\"lbl\">Postal code:</span><span class=\"ln-in\">{H(o.SenderPostalCode)}</span></div>";
        string Ln(string? v, string cls = "ln") => $"<div class=\"{cls}\">{H(v)}</div>";
        // Địa chỉ khách gõ nhiều dòng → nối thành 1 dòng.
        var address = string.Join(", ", (o.SenderAddress ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        // Shipper FWD (Ten_Khach_Cua_FWD) — 30/11/2026: thêm dòng cuối, chỉ in khi có.
        var fwd = string.IsNullOrWhiteSpace(o.ForwarderShipperName) ? ""
            : $"<div class=\"ln\"><span class=\"fwd-lbl\">Shipper FWD:</span> {H(o.ForwarderShipperName.Trim())}</div>";
        // Liên 2 (Việt An giữ): ô nhắc CS đây là khách mới, cùng dòng email (04/12/2026, trước ở dòng điện thoại).
        var email = newCustomerNote
            ? $"<div class=\"note-row\">{Ln(o.SenderEmail, "ln wrap")}<span class=\"new-cust\">Khách mới</span></div>"
            : Ln(o.SenderEmail, "ln wrap");
        // Địa chỉ dài (09/12/2026): không có Shipper FWD (thường trống) thì địa chỉ được 3 dòng — dùng chỗ của dòng đó, chữ 12px tới 110 ký tự,
        // dài hơn chữ 10,5px; có Shipper FWD thì 2 dòng, > 90 ký tự chữ 10,5px.
        var addrCls = fwd.Length == 0
            ? (address.Length > 110 ? "ln addr-sm addr-3" : "ln addr-3")
            : (address.Length > 90 ? "ln addr-sm" : "ln");
        return Ln(o.SenderName) + Ln(address, addrCls) + country + Ln(o.SenderContactName) + Ln(o.SenderPhone) + email + fwd;
    }

    /// <summary>
    /// Ref no. (mã tham chiếu của khách, cột <c>CustomerBill</c>, tối đa 50 ký tự) in bên phải thanh "1. Thông tin người gửi" ở cả 3 liên
    /// như bill hệ thống cũ (13/11/2026); trống thì không in. Không cắt ký tự: chọn cỡ chữ lớn nhất còn vừa 1 dòng
    /// (<see cref="RefNoClass"/>), cỡ 8px vẫn không vừa thì xuống dòng thứ 2. Hàm thuần — có test.
    /// </summary>
    internal static string RefNo(LegacyOrder o)
    {
        var refNo = o.CustomerBill?.Trim();
        if (string.IsNullOrEmpty(refNo)) return "";
        return $"<span class=\"ref-no {RefNoClass(refNo)}\"><i>Ref no.:</i> {H(refNo)}</span>";
    }

    /// <summary>Chỗ cho "Ref no.: …" trên thanh người gửi, tính bằng px ở trang in (bề ngang liên trừ tiêu đề thanh).</summary>
    private const double RefNoRoomPx = 248;

    /// <summary>
    /// Lớp cỡ chữ của Ref no.: ước bề ngang theo độ rộng ký tự Times New Roman đậm (em) — chữ hoa / W rộng hơn chữ số nhiều nên không
    /// đếm ký tự được. ref-12 … ref-8 = cỡ px vừa 1 dòng; ref-wrap = 8px, xuống dòng (50 ký tự rộng nhất vẫn ≤ 2 dòng). Hàm thuần — có test.
    /// </summary>
    internal static string RefNoClass(string refNo)
    {
        var em = 3.9 + TextEm(refNo); // 3.9em ≈ "Ref no.: "
        foreach (var px in new[] { 12, 11, 10, 9, 8 })
            if (em * px <= RefNoRoomPx) return $"ref-{px}";
        return "ref-wrap";
    }

    /// <summary>Bề ngang ước tính (em) của chữ Times New Roman đậm — chữ hoa / W rộng hơn chữ số, chữ có dấu tính như chữ thường.</summary>
    private static double TextEm(string text) => text.Sum(ch => ch switch
    {
        'W' or 'M' or 'm' or 'w' or '@' => 1.0,
        >= 'A' and <= 'Z' => 0.74,
        >= '0' and <= '9' => 0.5,
        >= 'a' and <= 'z' => 0.52,
        ' ' or '.' or ',' or ':' or ';' or '-' or '/' or '|' or '\'' or '(' or ')' => 0.34,
        _ => char.IsUpper(ch) ? 0.74 : 0.6
    });

    /// <summary>Chỗ cho dòng dịch vụ dưới số bill (ô .awb rộng 42mm ≈ 158px, chừa lề).</summary>
    private const double RouteRoomPx = 150;

    /// <summary>
    /// Lớp cỡ chữ dòng dịch vụ dưới số bill (18/11/2026): mã in ngắn (TBaseCode.Option2, vd "CT-Sin(Đ.Lạnh)") giữ 14px; không có mã thì in
    /// tên "Hãng - Hub" dài (vd "Chuyên tuyến - Sin (Đông lạnh)") — trước 14px cố định nên xuống dòng, dòng 2 tràn khỏi đầu liên cao 22mm
    /// bị che. Chọn cỡ lớn nhất còn vừa 1 dòng (14 → 8px); 8px vẫn không vừa thì route-wrap (8px, tối đa 2 dòng). Hàm thuần — có test.
    /// </summary>
    internal static string RouteClass(string text)
    {
        var em = TextEm(text);
        foreach (var px in new[] { 14, 13, 12, 11, 10, 9, 8 })
            if (em * px <= RouteRoomPx) return $"route-{px}";
        return "route-wrap";
    }

    private static string SlipHtml(OrderPrintModel m, CompanyInfo c, Slip slip, DateTime printedAt)
    {
        var o = m.Order;
        var bill = H(m.Bill);

        var signs = slip == Slip.Destination
            ? $"""
              <div class="sign"><div>Nhân Viên Giao hàng <i>(Delivered by)</i></div><div class="sign-date"><b>Ngày, giờ</b> <i>(Date /time)</i>:</div></div>
              <div class="sign"><div>Chữ ký người nhận <i>(Signed By Receiver)</i></div><div class="sign-date"><b>Ngày, giờ</b> <i>(Date /time)</i>:<br><i>NV kinh doanh</i> : {H(m.SalesName)}</div></div>
              """
            : $"""
              <div class="sign"><div>Chữ ký người gửi <i>(Sender's Signature)</i></div><div class="sign-date"><b>Ngày, giờ</b> <i>(Date /time)</i>: {SenderDateTime(o.CreateDate, printedAt)}</div></div>
              <div class="sign"><div>Nhân viên nhận hàng <i>(Picked up by)</i></div><div class="sign-date"><b>Ngày, giờ</b> <i>(Date /time)</i>:<br><i>NV kinh doanh</i> : {H(m.SalesName)}</div></div>
              """;

        var slipName = slip switch
        {
            Slip.Shipper => "Liên 1: người gửi lưu <i>(Slip 1: Saved By Shipper)</i>",
            Slip.Origin => "Liên 2: lưu bưu cục gốc <i>(Slip 2: Saved by original Post Office)</i>",
            _ => "Liên 3: lưu bưu cục Phát <i>(Slip 3: Saved by destination Post Office)</i>"
        };
        var total = slip == Slip.Destination ? "" : "<div class=\"total\">Tổng cước:</div>";

        return $"""
            <div class="slip" data-slip="{(int)slip}">
              <div class="box">
                <div class="s-head">
                  <img class="head-img" src="{HeaderDataUri.Value}" alt="Viet An Express · Tel {H(c.Phone)} · Hotline {H(c.Hotline)}">
                  <div class="awb">{Code128.Svg(m.Bill, 40)}<div class="awb-code">{H(m.Bill)}</div><div class="route {RouteClass(m.ServiceText)}">{H(m.ServiceText)}</div></div>
                </div>

                <div class="bar bar-ref"><span class="bar-title">1. Thông tin người gửi <i>(Sender's information)</i>:</span>{RefNo(o)}</div>
                <div class="sender">
                  <div class="qr">
                    <div class="qr-frame">{(slip == Slip.Shipper ? TrackingQr(c, m.Bill) : BillQr(m.Bill))}</div>
                    <a class="qr-cap{(slip == Slip.Shipper ? " track" : "")}" href="{H(TrackingUrl(c, m.Bill))}" target="_blank" rel="noopener noreferrer">{(slip == Slip.Shipper ? "Quét QR để tracking" : bill)}</a>
                  </div>
                  <div class="lines">{SenderLines(m, slip == Slip.Origin && m.NewCustomer)}</div>
                </div>

                <div class="bar">2. Thông tin người nhận(Consignee's information):</div>
                <div class="rows cnee">
                  {Row("C.Ty <i>(Company)</i>:", o.ConsigneeName)}
                  {Row("Địa chỉ <i>(Address)</i>:", o.ConsigneeAddress1)}
                  {Row("", o.ConsigneeAddress2)}
                  {Row("", o.ConsigneeAddress3)}
                  {Row2("Thành phố (City):", o.ConsigneeCity, "Tỉnh (State):", o.ConsigneeState)}
                  {Row2("<b>Nước <i>(Country)</i></b>:", o.ConsigneeCountry, "Postal code:", o.ConsigneePostalCode)}
                  {Row("Người liên hệ <i>(Contact name)</i>:", o.ConsigneeContactName)}
                  {Row("ĐT (Tel):", PhoneWithCode(o.ConsigneePhoneCode, o.ConsigneePhone))}
                  {Row("Email:", o.ConsigneeEmail)}
                </div>

                <div class="bar">3. Thông tin Đơn Hàng <i>(Shipment information)</i>:</div>
                <div class="rows ship">
                  {Row("Tên hàng (Content):", o.GoodsName, underline: false)}
                  {ValueRow(o)}
                </div>
                <div class="gap"></div>
                {Packages(m)}
                <div class="signs">{signs}</div>
              </div>
              <div class="s-foot">
                <div>{total}<div class="slip-name">{slipName}</div></div>
                <div class="foot-awb">{Code128.Svg(m.Bill, 30)}<div>{bill}</div></div>
              </div>
            </div>
            """;
    }

    private static string Packages(OrderPrintModel m)
    {
        var o = m.Order;
        var pk = m.Packages;
        string gross, vol;
        var dims = new List<string>();
        var compact = false;
        if (pk.Count > 0)
        {
            // Cân / kích thước không bắt buộc (12/11/2026): kiện không nhập thì ô TL thực / TL quy đổi để trống, không in "0.0"
            // (13/11/2026 người dùng chốt — bill vẫn in, phần kiện không có số liệu là bình thường).
            gross = KgOrBlank(pk.Sum(p => p.GrossKg));
            vol = KgOrBlank(pk.Sum(BillVolumeKg));
            // Kiện không khai D×R×C → không in "1*(0*0*0)".
            var measured = pk.Where(p => p.Length * p.Width * p.Height > 0).ToList();
            // Quá 6 dòng thì thu chữ / dòng để in tối đa 10 dòng trong cùng chiều cao khung (20/11/2026).
            compact = measured.Count > DimSlots;
            var slots = compact ? DimSlotsCompact : DimSlots;
            var shown = measured.Count > slots ? measured.Take(slots - 1) : measured;
            // Như hệ thống cũ: "TL thực 1 kiện | SL*(D*R*C)=TL quy đổi cả dòng", vd "8.0 | 5*(60*45*46)=125.0".
            dims.AddRange(shown.Select(p =>
                $"{H(Kg1(p.WeightKg))} | {p.Qty}*({Kg(p.Length)}*{Kg(p.Width)}*{Kg(p.Height)})=<b>{H(Kg1(BillVolumeKg(p)))}</b>"));
            if (measured.Count > slots) dims.Add($"… và {measured.Count - (slots - 1)} dòng kiện khác");
        }
        else
        {
            gross = o.WeightKg is > 0 ? Kg1(o.WeightKg) : "";
            vol = "";
        }
        while (dims.Count < (compact ? DimSlotsCompact : DimSlots)) dims.Add("");

        var pieces = m.TotalPieces;
        return $"""
            <div class="pkg">
              <div class="ph">Số kiện<br><i>(PCS)</i></div>
              <div class="ph">TL thực<br><i>(G.W)</i></div>
              <div class="ph">TL Qui Đổi<br><i>(Vol.W)</i></div>
              <div class="dims"><div class="dims-title">Kích thước (Dimensions)</div><div class="dim-grid{(compact ? " compact" : "")}">{string.Concat(dims.Select(d => $"<div class=\"dim\">{d}</div>"))}</div></div>
              <div class="pv pcs">{pieces}</div>
              <div class="pv w">{H(gross)}</div>
              <div class="pv w">{H(vol)}</div>
            </div>
            """;
    }

    private static string Row(string labelHtml, string? value, bool underline = true) =>
        $"<div class=\"row\"><div class=\"lbl\">{labelHtml}</div><div class=\"val{(underline ? " ln" : "")}\">{H(value)}</div></div>";

    /// <summary>
    /// Hàng "Giá trị (value invoice)": đơn có shipping fee thì in cùng hàng, bên phải (11/11/2026 người dùng chọn —
    /// hàng riêng làm liên cao quá khổ, mất phần đáy Tổng cước / mã vạch). Không có phí thì như cũ.
    /// </summary>
    private static string ValueRow(LegacyOrder o) => o.ShippingFee is > 0
        ? $"<div class=\"row\"><div class=\"lbl\">Giá trị (value invoice):</div><div class=\"val split\"><span>{H(Value(o))}</span>" +
          $"<span class=\"lbl\">Shipping fee:</span><span class=\"fee\">{H(ShippingFee(o))}</span></div></div>"
        : Row("Giá trị (value invoice):", Value(o), underline: false);

    private static string Row2(string labelHtml, string? value, string label2Html, string? value2) =>
        $"<div class=\"row\"><div class=\"lbl\">{labelHtml}</div><div class=\"val split\"><span class=\"ln ln-main\">{H(value)}</span>" +
        $"<span class=\"lbl\">{label2Html}</span><span class=\"ln ln-in\">{H(value2)}</span></div></div>";

    /// <summary>Shipping fee khách khai ở invoice: "12.50 USD" — bill chỉ in dòng này khi đơn có phí. Hàm thuần — có test.</summary>
    internal static string ShippingFee(LegacyOrder o) =>
        $"{(o.ShippingFee ?? 0).ToString("0.00", CultureInfo.InvariantCulture)} {(string.IsNullOrWhiteSpace(o.Currency) ? "USD" : o.Currency.Trim())}";

    internal static string Value(LegacyOrder o) =>
        o.GoodsValue is null ? "" : $"{(o.GoodsValue ?? 0).ToString("0.00", CultureInfo.InvariantCulture)} {o.Currency?.Trim()}".Trim();

    /// <summary>Tên nhân viên kinh doanh trên shipping mark, để trống nếu khách chưa có nhân viên.</summary>
    internal static string SaleTag(OrderPrintModel m) =>
        string.IsNullOrWhiteSpace(m.SalesShortName) ? "" : $"<div class=\"m-sale\">[{H(m.SalesShortName)}]</div>";

    internal static string TrackingUrl(CompanyInfo c, string bill) =>
        $"{c.PortalUrl.TrimEnd('/')}/tracking/{Uri.EscapeDataString(bill)}";

    /// <summary>
    /// QR liên 2-3 của bill A4: CHỈ chứa số bill thuần — CMS quét nhận đơn (cms.vietanexpress.com/HinhAnh_Order_Quy1.aspx) đọc số bill
    /// từ QR. 11/11/2026 trả lại như cũ: 10/11/2026 đổi thành link tracking thì CMS không nhận đơn. Link tracking vẫn ở số bill dưới QR
    /// (<see cref="TrackingUrl"/>, bấm được khi xem trên máy). QR shipping mark là số bill / số kiện (<see cref="PieceQr"/>).
    /// </summary>
    /// <summary>
    /// QR liên 1 (người gửi lưu, 11/11/2026): link {PortalUrl}/tracking/{số bill} — khách quét bằng điện thoại mở hành trình.
    /// Liên 2-3 dùng <see cref="BillQr"/> (số bill thuần cho CMS). Mức sửa lỗi M để link ~50 ký tự vẫn giữ ô mã to.
    /// </summary>
    internal static string TrackingQr(CompanyInfo c, string bill)
    {
        var code = bill.Trim();
        if (!PrintableBill(code))
            throw new ArgumentException("QR tra cứu phải lấy số bill thuần", nameof(bill));
        return QrSvg(TrackingUrl(c, code), true, QRCodeGenerator.ECCLevel.M);
    }

    /// <summary>Số bill thuần (chữ số); riêng bill đơn thử Open API "T0000012" / "T0000012-2" (không bao giờ có ở đơn thật).</summary>
    internal static bool PrintableBill(string code) =>
        code.Length > 0 && (code.All(char.IsAsciiDigit) || System.Text.RegularExpressions.Regex.IsMatch(code, @"\AT[0-9]{7}(-[0-9]{1,3})?\z"));

    internal static string BillQr(string bill, bool quietZone = true)
    {
        var code = bill.Trim();
        if (!PrintableBill(code))
            throw new ArgumentException("QR vận đơn phải là số bill thuần", nameof(bill));
        return QrSvg(code, quietZone);
    }

    /// <summary>QR của shipping mark: số bill / số kiện (vd 6166940/1), giống mã vạch trên cùng nhãn.</summary>
    /// <paramref name="quietZone"/>: false = bỏ viền trắng 4 ô trong mã (nhãn A6 có khung góc + lề trắng riêng, mã to như hệ thống cũ, 10/11/2026).
    internal static string PieceQr(string bill, int index, bool quietZone = true)
    {
        var code = bill.Trim();
        if (!PrintableBill(code) || index < 1)
            throw new ArgumentException("QR shipping mark phải là số bill / số kiện", nameof(bill));
        return QrSvg($"{code}/{index}", quietZone);
    }

    private static string QrSvg(string text, bool quietZone = true, QRCodeGenerator.ECCLevel level = QRCodeGenerator.ECCLevel.H)
    {
        // Dữ liệu ngắn giữ QR thưa, ô đen lớn; mức H giúp đọc khi bản in bị mờ/xước.
        using var data = QRCodeGenerator.GenerateQrCode(text, level);
        // Giữ vùng trắng 4 module, không cắt sát ô đen; SVG giữ nét vuông khi in PDF/giấy.
        return new SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", quietZone, SvgQRCode.SizingMode.ViewBoxAttribute);
    }

    /// <summary>
    /// Hình đầu chứng từ mặc định (logo + Viet An Express + Tel / Hotline / Website, người dùng cung cấp 26/10/2026)
    /// nhúng trong assembly → data URI, để trang in không phụ thuộc đường dẫn web. Đổi số điện thoại thì thay hình Assets/header.webp.
    /// </summary>
    internal static readonly Lazy<string> HeaderDataUri = new(() =>
    {
        using var s = typeof(BillA4).Assembly.GetManifestResourceStream("VietAnExpress.Shipments.header.webp");
        if (s is null) return "";
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return "data:image/webp;base64," + Convert.ToBase64String(ms.ToArray());
    });

    private static string H(string? value) => WebUtility.HtmlEncode(value?.Trim() ?? "");

    /// <summary>
    /// Ngày, giờ ở ô chữ ký người gửi: ngày tạo đơn + giờ in bill (giờ VN), vd "23/10/2026 14:20" — in lại khác ngày cũng chỉ lấy giờ in.
    /// Chưa có ngày tạo đơn thì dùng ngày in. Hàm thuần — có test.
    /// </summary>
    public static string SenderDateTime(DateTime? created, DateTime printedAt) =>
        $"{Date(created ?? printedAt)} {printedAt.ToString("HH:mm", CultureInfo.InvariantCulture)}";

    private static string Date(DateTime? value) => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";

    /// <summary>Ô kích thước: 3 hàng × 2 ô (11/11/2026; trước 4 hàng như mẫu cũ — bớt 1 hàng để ô chữ ký cao ~18 mm như hệ thống cũ).</summary>
    private const int DimSlots = 6;

    /// <summary>Quá 6 dòng kiện: 5 hàng × 2 ô, hàng thấp 2,76 mm (5 × 2,76 = 3 × 4,6 mm) — khung không cao thêm (20/11/2026).</summary>
    private const int DimSlotsCompact = 10;

    /// <summary>
    /// TL quy đổi in trên bill: SL × D×R×C / 5000, làm tròn LÊN 0.5 kg như hệ thống cũ (11.13 → 11.5, 10.89 → 11.0); số đã lưu thì giữ nguyên.
    /// (16/11/2026 thử tính lại theo ShippingRules cho mọi bill rồi người dùng chốt giữ cách cũ của bản build 2h chiều.)
    /// </summary>
    public static decimal BillVolumeKg(PrintPackage p) =>
        p.StoredVolumeKg ?? Math.Ceiling(p.Qty * p.Length * p.Width * p.Height / VolumeDivisor * 2) / 2;

    /// <summary>
    /// Cân in trên bill: ít nhất 1 chữ số thập phân như hệ thống cũ (33.0, 19.5); số lẻ thứ 2 thì in đủ (Ecommerce dưới 1 kg làm tròn 0,05 kg:
    /// 3.22 — trước "0.0" cắt còn 3.2, 11/11/2026). Hàm có test.
    /// </summary>
    internal static string Kg1(decimal? value) => (value ?? 0).ToString("0.0#", CultureInfo.InvariantCulture);

    /// <summary>Cân &gt; 0 thì như <see cref="Kg1"/>, 0 / không có thì chuỗi rỗng (ô trên bill để trống). Hàm thuần — có test.</summary>
    internal static string KgOrBlank(decimal? value) => value is > 0 ? Kg1(value) : "";

    private static string Kg(decimal? value) => (value ?? 0).ToString("0.##", CultureInfo.InvariantCulture);

    // ---------------- Điều khoản dịch vụ (rút ý từ bản đầy đủ ĐKDV-2026.09) ----------------

    /// <summary>Trang công khai bản Điều khoản đầy đủ: {PortalUrl}/dieu-khoan (portal chạy http — QR in trên giấy).</summary>
    internal static string TermsUrl(CompanyInfo c) => $"{c.PortalUrl.TrimEnd('/')}/dieu-khoan";

    /// <summary>
    /// Điều khoản dịch vụ in cạnh liên 1 (13/11/2026 thay bản chép theo bill hệ thống cũ): 6 mục rút ý từ bản đầy đủ ĐKDV-2026.09
    /// (web features/terms/content/dieu-khoan-dich-vu.txt), khung cuối có QR + link tới bản đầy đủ (<see cref="TermsUrl"/>).
    /// Tiêu đề không ghi "(bản rút gọn)" — người dùng chốt; câu "Đây là bản rút gọn." ở khung cuối giữ nguyên.
    /// </summary>
    internal static string Terms(CompanyInfo c) => $"""
        <div class="terms-col">
          <div class="t-title">ĐIỀU KHOẢN DỊCH VỤ</div>
          <p class="t-co">Công ty TNHH Dịch vụ Giao nhận Quốc tế Việt An (Viet An Express) <br><span class="nw">MST 0310278855</span> · <span class="nw">Giấy phép bưu chính số 74/GP-BTTTT ngày 24/02/2025</span></p>
          <p class="t-note">Vận đơn là hợp đồng dịch vụ bưu chính / vận chuyển. Người gửi ký vận đơn hoặc tạo đơn trực tuyến là đã đồng ý toàn bộ điều khoản. Bản đầy đủ ĐKDV-2026.09 niêm yết tại điểm phục vụ và trên website, được ưu tiên áp dụng khi có khác biệt.</p>

          <div class="t-h">1. Hàng hóa không nhận gửi</div>
          <p>- Hàng cấm lưu thông, cấm xuất khẩu tại Việt Nam; hàng nước đến cấm nhập khẩu; hàng gây nguy hiểm cho người khai thác và phương tiện.</p>
          <p>- Không vận chuyển bằng đường hàng không: pin lithium rời, sạc dự phòng, bình gas, bình xịt có áp suất, chất lỏng dễ cháy, diêm, bật lửa, thủy ngân, ắc quy axit, chất oxy hóa, chất ăn mòn.</p>
          <p>- Không nhận và không chịu trách nhiệm: tiền mặt, vàng, đá quý, giấy tờ có giá, đồ cổ, giấy tờ tùy thân bản gốc, sinh vật sống. Việt An Express được kiểm tra, từ chối, dừng vận chuyển và bàn giao cơ quan chức năng khi phát hiện vi phạm; không hoàn cước.</p>

          <div class="t-h">2. Nghĩa vụ của người gửi</div>
          <p>- Khai đúng, đủ nội dung, số lượng, giá trị hàng và tự chịu trách nhiệm về nội dung đã khai. Việt An Express nhận và giao theo kiện, không kiểm đếm hàng bên trong.</p>
          <p>- Tự đóng gói chịu được vận chuyển hàng không. Hàng dễ vỡ, giá trị cao phải báo trước và dùng dịch vụ đóng gói đảm bảo; không báo thì xử lý như hàng thường, không bồi thường hư hỏng do bao bì.</p>
          <p>- Cung cấp hóa đơn, chứng từ hải quan; bảo đảm người nhận đủ điều kiện nhập khẩu. Thanh toán đủ cước, phụ phí, thuế và phí phát sinh, kể cả khoản người nhận từ chối trả (trong 7 ngày kể từ khi được thông báo).</p>

          <div class="t-h">3. Cước, khai giá và thời gian</div>
          <p>- Cước áp dụng theo bảng giá niêm yết tại thời điểm nhận gửi, tính trên trọng lượng thực tế hoặc trọng lượng theo kích thước kiện (lấy số lớn hơn). Phụ phí nhiên liệu, mùa cao điểm và phụ phí của hãng vận chuyển tính theo mức tại thời điểm xuất hàng; Việt An Express được cân, đo lại tại kho trước khi xuất hàng.</p>
          <p>- Muốn được bồi thường theo giá trị thật, phải ghi ô "Khai giá" và nộp phí khai giá khi gửi; giá trị hóa đơn chỉ dùng để khai báo hải quan.</p>
          <p>- Thời gian toàn trình là dự kiến, không tính thời gian làm thủ tục hải quan, bị tạm giữ, ngày lễ của nước đến và các trường hợp bất khả kháng.</p>

          <div class="t-h">4. Nhận hàng và video khui hàng</div>
          <p>- Người nhận kiểm tra bên ngoài, đếm đủ số kiện trước khi ký nhận; bao bì bất thường phải lập Biên bản bất thường ngay khi phát.</p>
          <p>- Khiếu nại hư hỏng, bể vỡ, thiếu hàng bên trong bắt buộc có video khui hàng: quay liên tục ngay khi nhận, thấy rõ 6 mặt kiện, nhãn vận đơn và băng keo; gửi trong 24 giờ; giữ nguyên thùng, vật liệu chèn lót và hàng hư hỏng đến khi giám định xong.</p>

          <div class="t-h">5. Bồi thường</div>
          <p>- Chỉ bồi thường thiệt hại thực tế, trực tiếp; không bồi thường thiệt hại gián tiếp, lợi nhuận bị mất. Mức bồi thường đã bao gồm hoàn cước.</p>
          <p class="sub">+ Có khai giá: theo giá trị đã khai, tối đa bằng thiệt hại thực tế.</p>
          <p class="sub">+ Không khai giá, có hóa đơn: theo hóa đơn, tối đa 2.600.000 đ / vận đơn. Tài liệu: tối đa 1.500.000 đ / vận đơn.</p>
          <p class="sub">+ Không thấp hơn mức tối thiểu theo Nghị định 47/2011/NĐ-CP: 9 SDR/kg đối với hàng gửi bằng máy bay, tối thiểu 30 SDR / bưu gửi (SDR quy đổi theo tỷ giá Ngân hàng Nhà nước khi bồi thường).</p>
          <p>- Không bồi thường: hàng thuộc mục 1; lỗi của người gửi, bao bì không phù hợp, tính chất tự nhiên của hàng; không có video khui hàng; hàng bị cơ quan nhà nước tạm giữ, tịch thu, tiêu hủy; bất khả kháng; người nhận từ chối nhận hoặc không liên lạc được.</p>

          <div class="t-h">6. Khiếu nại và lưu ý khác</div>
          <p>- Thời hạn khiếu nại: 60 ngày kể từ ngày kết thúc thời gian toàn trình với hàng bị mất, phát chậm; 1 tháng kể từ ngày phát với hàng hư hỏng, mất một phần hoặc khiếu nại về giá cước. Hotline +84 909 805 845 · cskh@vietanexpress.com.vn.</p>
          <p>- Không phát được thì xử lý theo phương án người gửi đã chọn, phí hoàn hàng do người gửi chịu; quá 30 ngày không phản hồi, hàng được xử lý theo pháp luật và không được bồi thường.</p>
          <p>- Cung cấp thông tin xuất hóa đơn trong 20 ngày kể từ ngày gửi. Dữ liệu cá nhân chỉ dùng để chuyển phát, làm thủ tục hải quan và giải quyết khiếu nại (Luật Bảo vệ dữ liệu cá nhân 2025). Tranh chấp giải quyết tại Tòa án có thẩm quyền ở TP. Hồ Chí Minh.</p>
          <div class="t-full">
            <div class="t-qr">{QrSvg(TermsUrl(c), true, QRCodeGenerator.ECCLevel.M)}</div>
            <div class="t-full-text">
              Đây là bản rút gọn. Bản Điều khoản dịch vụ đầy đủ ĐKDV-2026.09 (41 điều) là bộ phận không tách rời của vận đơn và
              được ưu tiên áp dụng khi có khác biệt. Quét mã QR hoặc truy cập:<br>
              <span class="t-link">{H(TermsUrl(c))}</span><br>
              Bản giấy có tại mọi điểm phục vụ của Việt An Express. Người gửi ký vận đơn hoặc tạo đơn trực tuyến xác nhận đã đọc và đồng ý bản đầy đủ.
            </div>
          </div>
        </div>
        """;

    // ---------------- CSS riêng cho bill (A4 ngang) ----------------

    /// <summary>CSS trang bill: bill A4 + shipping mark in kèm (CSS nhãn A6 bọc trong <c>.bill-marks</c>).</summary>
    public static readonly string Css = SheetCss + LabelA6.InBillCss;

    private const string SheetCss = """
        /* A4 ngang, lề in 5 mm (11/11/2026 người dùng muốn sát lề hơn; trước 7 mm / 104%, 05/11 bỏ lề 2,54 cm cũ làm bill chỉ còn 86%).
           Bố cục giữ khổ 271,6 × 184 mm, phóng đều 105,5% → 286,5 × 194 mm vừa vùng in 287 × 200 mm, canh giữa chiều dọc.
           Xem trên màn hình cùng cỡ: viền trắng thay lề giấy, tờ xem đúng 297 × 210 mm như bản in. */
        @page { size: A4 landscape; margin: 5mm; }
        * { box-sizing: border-box; }
        /* Mọi chứng từ: font Times New Roman (05/11/2026 người dùng chọn: "Times New Roman", Times, serif; 12px; nội dung đậm 700). */
        body { margin: 0; font-family: "Times New Roman", Times, serif; font-size: 12px; color: #000; background: #e9ece9;
               -webkit-print-color-adjust: exact; print-color-adjust: exact; text-rendering: geometricPrecision; }
        .toolbar { position: sticky; top: 0; display: flex; gap: 12px; align-items: center; padding: 10px 16px; background: #1e6b2c; color: #fff; z-index: 1; font-family: "Times New Roman", Times, serif; font-size: 12px; }
        .toolbar button { padding: 6px 18px; border: 0; border-radius: 6px; background: #fff; color: #1e6b2c; font-weight: 700; cursor: pointer; }
        .toolbar .hint { opacity: .85; }
        .sheet { box-sizing: content-box; width: 271.6mm; height: 184mm; zoom: 1.055; padding: 0; border: solid #fff; border-width: 7.5mm 5mm 7.6mm;
                 margin: 16px auto; background: #fff; box-shadow: 0 2px 10px rgba(0,0,0,.15);
                 display: grid; grid-template-columns: 1fr 1fr; grid-template-rows: minmax(0, 1fr); gap: 9mm; overflow: hidden; break-after: page; page-break-after: always; }
        .sheet:last-of-type { break-after: auto; page-break-after: auto; }
        .slip { display: flex; flex-direction: column; min-width: 0; height: 100%; }
        .box { border: 2px solid #000; flex: 1; display: flex; flex-direction: column; min-height: 0; }
        .s-head { display: grid; grid-template-columns: 28mm 1fr 42mm; gap: 2mm; align-items: center; padding: 1mm 3mm; height: 22mm; }
        /* Hình đầu chiếm 2 cột trái (logo + tên + liên hệ), canh trái, giữ tỉ lệ. */
        .head-img { grid-column: 1 / 3; width: 100%; height: 20mm; object-fit: contain; object-position: left center; }
        .head-img.logo-custom { object-position: left top; }
        .awb { text-align: center; font-family: "Times New Roman", Times, serif; }
        .awb .barcode { display: block; width: 100%; height: 9mm; }
        /* Số bill (OrderNumber) dưới mã vạch: to, chữ thường (không đậm), căn giữa */
        .awb-code { margin-top: .6mm; font-size: 22px; font-weight: 400; line-height: 1.05; white-space: nowrap; }
        .awb-no { margin-top: .6mm; font-size: 20px; font-weight: 400; line-height: 1.05; white-space: nowrap; }
        .awb-no small { font-size: 14px; }
        .route { font-size: 14px; font-weight: 700; line-height: 1.1; white-space: nowrap; }
        .route-13 { font-size: 13px; } .route-12 { font-size: 12px; } .route-11 { font-size: 11px; } .route-10 { font-size: 10px; }
        .route-9 { font-size: 9px; } .route-8 { font-size: 8px; }
        .route-wrap { font-size: 8px; white-space: normal; overflow-wrap: anywhere; max-height: 2.2em; overflow: hidden; }
        .bar { background: #92d050; font-weight: 700; padding: .4mm 1.5mm; border-top: 1.5px solid #000; border-bottom: 1.5px solid #000; }
        /* Thanh người gửi kèm Ref no. canh phải (13/11/2026, như bill cũ); không có Ref no. thì thanh như cũ. */
        /* Tiêu đề gói 1 khối (flex chia đều từng mẩu chữ làm dấu ":" trôi ra giữa thanh); Ref no. chiếm phần còn lại, canh phải. */
        .bar-ref { display: flex; align-items: baseline; gap: 3mm; }
        .bar-title { flex: none; white-space: nowrap; }
        .ref-no { flex: 1 1 auto; min-width: 0; text-align: right; white-space: nowrap; }
        .ref-11 { font-size: 11px; }
        .ref-10 { font-size: 10px; }
        .ref-9 { font-size: 9px; }
        .ref-8 { font-size: 8px; }
        /* Ref no. quá dài (vd 50 chữ hoa): 8px, nối ngay sau "Ref no.:" rồi ngắt sang dòng thứ 2 — không cắt mất ký tự. */
        .ref-wrap { font-size: 8px; line-height: 1.1; white-space: normal; word-break: break-all; }
        /* minmax(0, 1fr): tên / địa chỉ dài không kéo giãn cột nội dung tràn qua khung liên (11/11/2026, lỗi tên công ty dài). */
        .sender { display: grid; grid-template-columns: 50mm minmax(0, 1fr); padding: 1mm 3mm 0 0; }
        .qr { display: flex; flex-direction: column; align-items: center; justify-content: center; }
        /* Vùng trắng 4 module nằm sẵn trong SVG nên khung không cần lề trong: mã ~22 mm (trước ~16 mm). */
        /* QR người gửi 28 mm (11/11/2026; trước 30 mm) — khung người gửi thấp 2 mm, nhường chỗ ô chữ ký. */
        .qr-frame { position: relative; width: 28mm; height: 28mm; padding: 0; background: #fff; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
        /* Khung QR chỉ 4 góc chữ L 4 mm (16/11/2026; trước là 2 ngoặc [ ] chạy hết cạnh trái / phải). */
        .qr-frame::before { content: ""; position: absolute; inset: 0; pointer-events: none;
          background:
            linear-gradient(#000, #000) left top / 4mm 2px, linear-gradient(#000, #000) left top / 2px 4mm,
            linear-gradient(#000, #000) right top / 4mm 2px, linear-gradient(#000, #000) right top / 2px 4mm,
            linear-gradient(#000, #000) left bottom / 4mm 2px, linear-gradient(#000, #000) left bottom / 2px 4mm,
            linear-gradient(#000, #000) right bottom / 4mm 2px, linear-gradient(#000, #000) right bottom / 2px 4mm;
          background-repeat: no-repeat; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
        .qr-frame svg { display: block; width: 100%; height: 100%; shape-rendering: crispEdges; }
        .qr-cap { color: #000; font-size: 14px; font-weight: 700; text-decoration: none; margin-top: .5mm; }
        /* Liên 1: QR là link tracking → ghi lời nhắc thay số bill (16/11/2026); liên 2-3 vẫn số bill (QR số bill cho CMS quét). */
        .qr-cap.track { font-size: 10px; white-space: nowrap; }
        .lines { display: flex; flex-direction: column; min-width: 0; }
        .ln { border-bottom: 1px dashed #000; min-height: 4.6mm; line-height: 4.6mm; font-weight: 700; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
        .split { display: flex; gap: 2mm; align-items: flex-end; }
        .split > span:first-child { flex: 1; }
        .split .lbl { font-weight: 400; white-space: nowrap; border: 0; }
        .ln-in { min-width: 18mm; }
        .fwd-lbl { font-weight: 400; }
        .lines .split { border-bottom: 0; }
        .lines .split > span:first-child { border-bottom: 1px dashed #000; }
        .lines .split .ln-in { border-bottom: 1px dashed #000; }
        /* Mục 1 (người gửi) và mục 2 (người nhận, 05/11/2026): kẻ dòng chấm chấm dưới phần nội dung; chữ cùng 1 cỡ. */
        .lines .ln, .lines .split > span:first-child, .lines .split .ln-in { border-bottom-style: dotted; border-bottom-width: .8px; }
        .cnee .ln { border-bottom: .8px dotted #000; }
        /* Dòng nước + postal code người gửi (10/12/2026): như dòng người nhận — chấm dưới ô nước và ô postal code, nhãn không kẻ
           (trước khung dòng cũng kẻ → 2 đường). */
        .lines .ln.split { border-bottom: 0; }
        .lines .ln.split .lbl { margin-left: 4mm; }
        .lines .ln.split .ln-in { flex: 0 0 16mm; }
        /* Ô nội dung như bill hệ thống cũ (người dùng đo 05/11/2026): Times New Roman 12px đậm, cao 13,6px + 2px trên dưới, lề 10px, chấm 0,8px. */
        .lines .ln, .row .val.ln, .row .split .ln { line-height: 13.6px; min-height: 17.6px; padding: 2px 10px; }
        .lines .split, .row .split { padding: 0; }
        .lines .split > span:first-child, .lines .split .ln-in { padding: 2px 10px; line-height: 13.6px; }
        .ship .row .val { padding-left: 10px; padding-right: 10px; }
        /* Dòng cuối mục người gửi của đơn hệ thống cũ (địa chỉ CS ghi ở cột Email): cho xuống tối đa 2 dòng như bill cũ. */
        .lines .ln.wrap { white-space: normal; text-overflow: clip; line-height: 13.6px; max-height: 32px; }
        /* Tên / người liên hệ / địa chỉ dài (người gửi, người nhận): xuống tối đa 2 dòng trong khung thay vì tràn hoặc mất chữ (11/11/2026). */
        .lines > .ln:not(.split), .note-row > .ln, .row .val.ln { white-space: normal; overflow-wrap: anywhere; text-overflow: clip;
          display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; max-height: 31.2px; }
        .lines .ln.addr-sm { font-size: 10.5px; }
        .lines > .ln.addr-3 { -webkit-line-clamp: 3; max-height: 44.8px; }
        .lines .split > span:first-child, .lines .split .ln-in { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
        /* Chữ nhắc khách mới bên phải số điện thoại người gửi (liên 2). */
        .note-row { display: flex; align-items: flex-end; border-bottom: .8px dotted #000; }
        .lines .note-row > .ln { flex: 1; min-width: 0; border-bottom: 0; }
        .new-cust { flex: none; margin: 1px 4px 1px 8px; padding: 0 8px; border: 1px solid #000; font-size: 12px; font-weight: 700; line-height: 13.6px; white-space: nowrap; }
        .cnee .split .lbl { border-bottom: 0; }
        .cnee, .cnee .lbl, .cnee .val, .cnee .val span, .cnee i, .cnee b { font-size: 12px; }
        .rows { padding: .5mm 3mm 0 0; }
        .row { display: grid; grid-template-columns: 50mm minmax(0, 1fr); gap: 2mm; align-items: end; min-height: 4.6mm; }
        .row .lbl { text-align: right; white-space: nowrap; line-height: 4.6mm; }
        .row .val { min-height: 4.6mm; line-height: 4.6mm; font-weight: 700; min-width: 0; }
        .row .val:not(.ln) { border: 0; }
        .row .split { font-weight: 700; }
        .ln-main { flex: 1; }
        /* Mục người nhận như bảng hệ thống cũ (05/11/2026): nhãn 150px · giá trị Thành phố 160px (02/12, trước 120px) · nhãn Tỉnh 80px · giá trị Tỉnh phần còn lại;
           chữ dài xuống dòng (vd "SPRINGVALE SOUTH") thay vì bị cắt. */
        .cnee .row, .ship .row { grid-template-columns: 150px minmax(0, 1fr); gap: 0; }
        .cnee .row > .lbl { padding: 2px 0; line-height: 13.6px; }
        /* 02/12/2026: ô Thành phố 120 → 160px (vd "ANTANANARIO" không còn rơi 1-2 chữ xuống dòng), ô Tỉnh hẹp lại tương ứng. */
        .cnee .row .split { display: grid; grid-template-columns: 160px 80px minmax(0, 1fr); gap: 0; align-items: end; }
        .cnee .row .split .lbl { text-align: right; padding: 2px 6px 2px 0; line-height: 13.6px; }
        .cnee .row .split .ln { white-space: normal; overflow-wrap: anywhere; text-overflow: clip; }
        /* Khung người nhận thấp 2 mm (11/11/2026): 9 dòng × 0,8px đệm trên / dưới ít hơn ≈ 2 mm, nhường chỗ ô chữ ký. */
        .cnee .row .val.ln, .cnee .row .split .ln, .cnee .row > .lbl, .cnee .row .split .lbl { padding-top: 1.6px; padding-bottom: 1.6px; min-height: 16.8px; }
        .ship .row { min-height: 6mm; border-bottom: 1.5px solid #000; margin-right: -3mm; padding-right: 3mm; }
        .ship .row .lbl { line-height: 6mm; }
        .gap { height: 1mm; border-bottom: 2px solid #000; }
        /* Lưới 4 cột (05/11/2026): số kiện / TL thực / TL quy đổi nằm đúng giữa phần ô dưới tiêu đề (bảng cũ dồn khoảng trống vào dòng tiêu đề). */
        /* Khung kiện giãn lấp chỗ trống còn lại (ô chữ ký cố định ~18 mm khi in, 11/11/2026). */
        .pkg { display: grid; grid-template-columns: 16mm 19mm 19mm 1fr; grid-template-rows: auto 1fr; flex: 1 0 auto; }
        .pkg .ph, .pkg .pv { border-right: 1.5px solid #000; text-align: center; padding: .5mm 1mm; }
        .pkg .ph { font-weight: 700; line-height: 1.15; }
        .pkg .pv { display: flex; align-items: center; justify-content: center; min-height: 8mm; }
        .pkg .dims { grid-column: 4; grid-row: 1 / 3; font-weight: 400; text-align: left; padding: .5mm 2mm; }
        .dims-title { text-align: center; font-weight: 700; }
        .dim-grid { display: grid; grid-template-columns: 1fr 1fr; }
        .dim { border-bottom: 1px dotted #000; min-height: 4.6mm; line-height: 4.6mm; padding-right: 2mm; font-size: 10px; white-space: nowrap; overflow: hidden; }
        .dim-grid.compact .dim { min-height: 2.76mm; line-height: 2.76mm; font-size: 8.5px; }
        /* Số kiện, TL thực, TL quy đổi cùng 1 cỡ. */
        .pkg .pcs, .pkg .w { font-size: 20px; font-weight: 700; }
        /* Chân liên (mã vạch + số bill) cao đúng nội dung (trước cố định 12 mm nhưng cần ~14 mm → nội dung dài, vd thành phố 2 dòng, đẩy số bill
           ra ngoài trang bị cắt — in thật 11/11/2026); ô chữ ký 17,2 mm × zoom in 1,0495 ≈ 18 mm khi in — như hệ thống cũ (người dùng đo thước 11/11/2026; trước ~13 mm);
           đơn nội dung quá dài (mọi ô 2 dòng) thì ô chữ ký tự co, tối thiểu 9 mm — số bill ở chân không bị đẩy ra ngoài trang. */
        .signs { display: grid; grid-template-columns: 1fr 1fr; flex: 0 1 17.2mm; min-height: 9mm; overflow: hidden; border-top: 1.5px solid #000; }
        .sign { display: flex; flex-direction: column; justify-content: space-between; padding: 1mm 2mm; }
        .sign + .sign { border-left: 1.5px solid #000; }
        .sign-date { font-size: 10px; line-height: 1.2; }
        .s-foot { display: flex; flex: 0 0 auto; justify-content: space-between; align-items: center; padding: .5mm 3mm 0; }
        .s-foot > div:first-child { flex: 1; min-width: 0; padding-right: 2mm; }
        .total { font-size: 16px; font-weight: 700; margin-bottom: 1.5mm; }
        .slip-name { font-size: 10px; }
        .foot-awb { flex: none; width: 42mm; text-align: center; font-family: "Times New Roman", Times, serif; font-size: 18px; font-weight: 400; line-height: 1.1; }
        .foot-awb .barcode { display: block; width: 100%; height: 7mm; }
        /* Điều khoản cạnh liên 1 (13/11/2026, bản rút ý ĐKDV-2026.09 — theo file mẫu bill A4 mới): tiêu đề + dòng công ty canh giữa,
           khung cuối QR 20 mm + link bản đầy đủ. Chữ 9,1px (mẫu 9,6px) cho vừa khung liên 184 mm của bill thật. */
        .terms-col { font-size: 9.1px; line-height: 1.22; text-align: justify; overflow: hidden; }
        .terms-col p { margin: 0 0 .55mm; }
        .terms-col .sub { padding-left: 3.5mm; }
        /* 16/11/2026: điều khoản viết như văn bản thường — chỉ tiêu đề in đậm, mục / ghi chú / link không đậm, không nghiêng. */
        .t-title, .t-h { margin: .6mm 0 .3mm; }
        .t-title { font-weight: 700; }
        .terms-col .t-title { text-align: center; font-size: 11.5px; margin-bottom: .8mm; }

        .terms-col .t-co { text-align: center; margin-bottom: .8mm; }
        .terms-col .nw { white-space: nowrap; }
        .terms-col .t-full { display: grid; grid-template-columns: 20mm 1fr; gap: 2.5mm; align-items: center; margin-top: 1.5mm; padding: 1.2mm 2mm; border: 1px solid #111; }
        .terms-col .t-qr { width: 20mm; height: 20mm; }
        .terms-col .t-qr svg { width: 100%; height: 100%; display: block; }
        .terms-col .t-full-text { font-size: 9px; line-height: 1.25; text-align: left; }
        .terms-col .t-link { font-size: 9.5px; word-break: break-all; }
        @media print {
          body { background: #fff; }
          .toolbar { display: none; }
          /* Lề in (16/11/2026 người dùng chốt, 2 lần): sáng nới lề để nhân viên ghi chú (zoom 1,0495 → 1,0383, trái 8 · phải 7 · trên 8,7 mm);
             chiều giảm thêm 1% (zoom 1,0383 × 0,99 = 1,0279) → khung ≈ 279,2 × 189,1 mm, phần dư chia đều 2 bên:
             trái 5 mm (@page) + 4,281 × 1,0279 = 9,4 mm · phải ≈ 8,4 mm · trên 5 + 4,524 × 1,0279 = 9,65 mm · dưới ≈ 11,25 mm.
             Bản lề 10 mm zoom 1,01 đã bị chê bill nhỏ (11/11/2026) — đừng giảm zoom thêm nếu chưa hỏi. */
          .sheet { border: 0; zoom: 1.0279; margin: 4.524mm 0 0 4.281mm; box-shadow: none; }
        }
        """;
}
