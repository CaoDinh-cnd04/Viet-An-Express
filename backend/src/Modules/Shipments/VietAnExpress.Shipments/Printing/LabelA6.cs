using System.Globalization;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;
using static VietAnExpress.Shipments.Printing.Doc;

namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Shipping mark A6 (105 × 148 mm, khổ A6 chuẩn để máy in chọn đúng giấy A6): 1 nhãn / kiện để dán lên thùng.
/// 10/11/2026 bỏ trang vận đơn A6 "Liên 1" (trước in trước các nhãn, xem git) — vận đơn in ở Bill A4.
/// In giấy A4 ngang: mỗi nhãn đúng khổ A5 (nửa tờ A4, 148 × 210 mm), 2 nhãn / tờ, không khung nét đứt.
/// </summary>
internal static class LabelA6
{
    public static string Render(OrderPrintModel m, CompanyInfo c, DateTime printedAt) => string.Concat(Marks(m, c, printedAt));

    /// <summary>Từng nhãn (1 / kiện) — bill A4 ghép 2 nhãn / tờ A4 (<see cref="BillA4"/>).</summary>
    public static IReadOnlyList<string> Marks(OrderPrintModel m, CompanyInfo c, DateTime printedAt)
    {
        var pieces = BillA4.PieceList(m.Packages, m.Order.Pieces ?? 1);
        return pieces.Select((p, i) => Mark(m, c, printedAt, i + 1, pieces.Count, p)).ToList();
    }

    // ---------------- Shipping mark (1 / kiện) ----------------

    private static string Mark(OrderPrintModel m, CompanyInfo c, DateTime printedAt, int index, int total, PrintPackage? piece)
    {
        var o = m.Order;
        var pieceNo = $"{m.Bill}/{index}";
        var gw = BillA4.PieceWeight(m, piece, total).ToString("0.00", CultureInfo.InvariantCulture);
        var dim = piece is null ? "<b>0</b>*<b>0</b>*<b>0</b>" : $"<b>{Qty(piece.Length)}</b>*<b>{Qty(piece.Width)}</b>*<b>{Qty(piece.Height)}</b>";
        // Kích thước có số lẻ dài (vd 108.25*132.5*123.75) → chữ nhỏ lại để vẫn nằm cùng hàng với mã vạch.
        var dimClass = piece is not null && $"{Qty(piece.Length)}*{Qty(piece.Width)}*{Qty(piece.Height)}".Length > 11 ? "m-wd sm" : "m-wd";
        var phone = BillA4.PhoneWithCode(o.ConsigneePhoneCode, o.ConsigneePhone);

        return $"""
            <section class="page a6 mark">
              <div class="box">
                {Head(m, c, Code128.Svg(pieceNo, 36), $"<div class=\"awb-no\">{H(m.Bill)} <small>/{index}</small></div>", m.ShippingMarkLogo)}
                <div class="m-title"><span class="m-t1">SHIPPING MARK</span><span class="m-t2"><i>HAWB:</i></span><b>{H(m.Bill)}</b></div>
                <div class="bar center"><i>Ref no.:</i> {H(o.CustomerBill)}</div>
                <div class="m-dest">
                  <div class="qr-frame">{BillA4.PieceQr(m.Bill, index, quietZone: false)}</div>
                  <div class="m-dest-txt"><div class="m-dest-lbl">DESTINATION</div><div class="m-dest-code">{H(m.Destination)}</div></div>
                </div>
                <div class="m-pcs"><i>Pcs no:</i><b>{index} / {total}</b></div>
                <div class="bar who sender-part"><i>Sender</i>:</div>
                <div class="party small sender-part">
                  <div><i>Co.</i> <b>: {H(o.SenderName)}</b></div>
                  <div><i>Att</i> <b>: {H(o.SenderContactName)}</b></div>
                </div>
                <div class="bar who"><i>Consignee</i>:</div>
                <div class="party">
                  <div><i>Co.</i> <b>: {H(o.ConsigneeName)}</b></div>
                  <div class="addr"><i>Add</i><b>: {H(ConsigneeAddress(o))}</b></div>
                  <div class="indent"><b>{H(CityLine(o))}</b></div>
                  <div><i>Att</i> <b>: {H(o.ConsigneeContactName)}</b> | <i>Tel</i> <b>: {H(phone)}</b></div>
                </div>
              </div>
              <div class="m-foot">
                <div class="foot-awb">{Code128.Svg(pieceNo, 30)}<div>{H(pieceNo)}</div></div>
                <div class="m-wd">G.W: <b>{gw}kg</b></div>
                <div class="{dimClass}">{BillA4.SaleTag(m)}DIM: {dim} cm</div>
              </div>
              <div class="m-date">{Date(printedAt)}</div>
            </section>
            """;
    }

    private static string Head(OrderPrintModel m, CompanyInfo c, string barcodeSvg, string awbHtml, string? logo = null) => $"""
        <div class="head">
          <img class="head-img{(logo is null ? "" : " logo-custom")}" src="{logo ?? BillA4.HeaderDataUri.Value}" alt="Viet An Express · Tel {H(c.Phone)} · Hotline {H(c.Hotline)}">
          <div class="awb">{barcodeSvg}{awbHtml}<div class="route">{H(m.ServiceText)}</div></div>
        </div>
        """;

    private static string ConsigneeAddress(LegacyOrder o) => Join(" , ", o.ConsigneeAddress1, o.ConsigneeAddress2, o.ConsigneeAddress3);

    private static string CityLine(LegacyOrder o) => Join(", ", o.ConsigneeCity, o.ConsigneeState, o.ConsigneePostalCode, o.ConsigneeCountry);

    // ---------------- CSS (A6: 105 × 148 mm) ----------------

    /// <summary>
    /// CSS nhãn: tự dàn theo khổ giấy của máy in (10/11/2026) — "In lần lượt tất cả" lúc tạo đơn không chọn được khổ cho từng loại:
    /// không ép @page size, trình duyệt lấy khổ giấy máy in; giấy hẹp (máy in A6 / nhiệt) → nhãn A6, giấy rộng ≥ 180 mm (A4) → bố cục nửa tờ A4
    /// (A4 dọc tự xoay ngang). Media query lúc in tính theo khổ giấy (Chrome / Edge). Chỉ 1 nút "In" (10/11/2026 bỏ 2 nút A6 / A4 để khỏi bấm nhầm).
    /// </summary>
    public static readonly string Css = BaseCss +
        "@media print and (min-width: 180mm) and (max-width: 230mm) { @page { size: 297mm 210mm; } }\n" +
        "@media print and (min-width: 180mm) {\n" + A4Css("body") + "}\n";

    /// <summary>
    /// Shipping mark in kèm bill A4 (11/11/2026): y như nhãn in máy in A4 (2 nhãn A5 / tờ A4 ngang, <see cref="A4Css"/>), CSS gói trong
    /// khung <c>.bill-marks</c> để không lẫn CSS bill. Khung dùng trang in riêng "marks" lề 0 (bill lề 7 mm), sang tờ mới sau trang bill.
    /// </summary>
    public static readonly string InBillCss =
        "@page marks { size: 297mm 210mm; margin: 0; }\n" +
        // Phần A4 gói bằng "body .bill-marks" (thêm 1 thẻ) để giữ đúng độ ưu tiên như nhãn riêng (ở đó là "body .m-t1" so với ".m-title span").
        CssScope.Prefix(BaseCss, ".bill-marks") + CssScope.Prefix(A4Css("body"), "body .bill-marks") +
        // Khung đặt CUỐI: "body { margin: 0 }" của nhãn sau khi gói thành ".bill-marks { margin: 0 }" — đặt trước thì đè mất (11/11/2026).
        // Mỗi tờ .mark-sheet = 1 tờ A4 ngang 2 nhãn A5: xem trên màn hình như tờ giấy (giống trang bill / hệ thống cũ), in ra đúng như vậy.
        "body .bill-marks { page: marks; break-before: page; page-break-before: always; margin: 0; background: none; }\n" +
        "body .bill-marks .mark-sheet { width: 297mm; height: 210mm; margin: 16px auto; overflow: hidden; background: #fff; box-shadow: 0 2px 10px rgba(0,0,0,.15);\n" +
        "  break-after: page; page-break-after: always; }\n" +
        "body .bill-marks .mark-sheet:last-child { break-after: auto; page-break-after: auto; }\n" +
        "body .bill-marks .a6 { box-shadow: none; }\n" +
        // Khung QR liên bill vẽ 4 góc chữ L bằng nền của ".qr-frame::before" (BillA4, 16/11/2026) — áp lây sang QR shipping mark in kèm,
        // chồng lên ngoặc [ ] của nhãn thành góc đôi lệch (19/11/2026) → bỏ nền đó trên nhãn.
        "body .bill-marks .qr-frame::before { background: none; }\n" +
        // Nút "Ẩn / hiện người gửi" của trang bill A4 (11/11/2026): class no-sender ở body, ngoài khung → viết riêng (bản gói thành
        // ".bill-marks .no-sender …" không khớp). Chỉ ẩn mục Sender trên shipping mark; liên bill vẫn đủ người gửi.
        "body.no-sender .bill-marks .sender-part { display: none; }\n" +
        // 02/12/2026: bấm ẩn người gửi thì ẩn luôn logo trên shipping mark (giữ chỗ, mã vạch không xê dịch).
        "body.no-sender .bill-marks .mark .head-img { visibility: hidden; }\n" +
        "body.no-sender .bill-marks .mark .party { font-size: 12px; line-height: 1.3; }\n" +
        "@media print { body .bill-marks .mark-sheet { margin: 0; box-shadow: none; } }\n";

    private const string BaseCss = """
        @page { margin: 0; }
        * { box-sizing: border-box; }
        /* Times New Roman như mọi chứng từ (05/11/2026), chữ nhỏ nhất 8px (trước 6px): máy in nhiệt 203 dpi in rõ, không đứt nét. */
        body { margin: 0; font-family: "Times New Roman", Times, "PMingLiU", "MingLiU", "SimSun", "MS Mincho", serif; font-size: 9px; color: #000; background: #e9ece9;
               -webkit-print-color-adjust: exact; print-color-adjust: exact; text-rendering: geometricPrecision; }
        .toolbar { position: sticky; top: 0; display: flex; gap: 12px; align-items: center; padding: 10px 16px; background: #1e6b2c; color: #fff; z-index: 1; font-size: 12px; }
        .toolbar button { padding: 6px 18px; border: 0; border-radius: 6px; background: #fff; color: #1e6b2c; font-weight: 700; cursor: pointer; }
        .toolbar .hint { opacity: .85; }
        /* Nút "Ẩn / hiện người gửi" (05/11/2026, như nút Show/Hide Sender của hệ thống cũ): ẩn mục Sender khỏi nhãn khi in. */
        .no-sender .sender-part { display: none; }
        /* 02/12/2026: ẩn người gửi thì ẩn luôn logo trên shipping mark (giữ chỗ, mã vạch không xê dịch). */
        .no-sender .mark .head-img { visibility: hidden; }
        .a6 { width: 105mm; height: 148mm; padding: 3mm; margin: 16px auto; background: #fff; box-shadow: 0 2px 10px rgba(0,0,0,.15);
              display: flex; flex-direction: column; overflow: hidden; break-after: page; page-break-after: always; }
        .a6:last-of-type { break-after: auto; page-break-after: auto; }
        .box { border: 1px solid #000; display: flex; flex-direction: column; flex: none; }
        .head { display: grid; grid-template-columns: 22mm 1fr 31mm; gap: 1.5mm; align-items: center; padding: 1mm 1.5mm; height: 23mm; border-bottom: 1px solid #000; }
        /* Hình đầu chiếm 2 cột trái (logo + tên + liên hệ), canh trái, giữ tỉ lệ. */
        .head-img { grid-column: 1 / 3; width: 100%; height: 21mm; object-fit: contain; object-position: left center; }
        /* Logo riêng của khách (shipping mark): nhỏ lại cho cân với mã vạch bên phải (23/11/2026, trước chiếm hết 2 cột, cao 21mm). */
        .head-img.logo-custom { width: auto; max-width: 48mm; height: auto; max-height: 13mm; align-self: center; justify-self: start; }
        .awb { text-align: center; line-height: 1.1; font-family: "Times New Roman", Times, serif; }
        .awb .barcode { display: block; width: 100%; height: 8mm; }
        /* Mã bill dưới mã vạch: chữ thường, cỡ tự nhiên, căn giữa (không kéo giãn bằng mã vạch) */
        .awb-code { margin-top: .5mm; font-size: 14px; font-weight: 400; line-height: 1.05; white-space: nowrap; }
        .awb-no { margin-top: .3mm; font-size: 15px; font-weight: 400; line-height: 1.05; white-space: nowrap; }
        .awb-no small { font-size: 11px; }
        /* Tuyến dài (CT-AU_Toll(T.Phẩm/M.Phẩm)): chữ nhỏ, tối đa 2 dòng — không đẩy cao phần đầu nhãn . */
        .route { font-size: 8px; font-weight: 700; line-height: 1.1; max-height: 2.2em; overflow: hidden; overflow-wrap: anywhere; }
        .bar { background: none; font-size: 11px; font-weight: 700; padding: .2mm 1.5mm; border-top: 1px solid #000; border-bottom: 1px solid #000; }
        .bar.center { text-align: center; }
        /* Thanh Sender / Consignee 13px, đậm, giữ nghiêng cho dễ đọc khi in (19/11/2026, trước 11px). */
        .bar.who { font-size: 13px; font-weight: 900; }
        .head + .bar, .m-title + .bar, .m-pcs + .bar { border-top: 0; }
        .qr-frame { position: relative; width: 17mm; height: 17mm; padding: 1.2mm; background: #fff; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
        .qr-frame::before, .qr-frame::after { content: ""; position: absolute; top: 0; bottom: 0; width: 2.5mm; border: 1px solid #000; }
        .qr-frame::before { left: 0; border-right: 0; }
        .qr-frame::after { right: 0; border-left: 0; }
        .qr-frame svg { display: block; width: 100%; height: 100%; shape-rendering: crispEdges; }
        .party { padding: .5mm 1.5mm; font-size: 11.5px; line-height: 1.25; }
        .party > div { overflow: hidden; }
        /* Địa chỉ tối đa 3 dòng, cắt đúng ranh giới dòng (max-height 3.5em cắt ngang dòng 3 khi ẩn người gửi, 10/11/2026). */
        .party .addr { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 3; }
        .party .indent { padding-left: 4mm; }
        .party.small { font-size: 10px; line-height: 1.25; }
        /* Mã vạch số bill/số kiện để máy quét kho đọc: đủ rộng (vạch ≥ 0,3mm) và cao */
        .foot-awb { flex: none; width: 38mm; text-align: center; font-family: "Times New Roman", Times, serif; font-size: 15px; font-weight: 400; line-height: 1.1; }
        .foot-awb .barcode { display: block; width: 100%; height: 10mm; }
        /* A6: "SHIPPING MARK" / "HAWB:" xếp 2 dòng bên trái số bill to; giấy A4 tách "SHIPPING MARK" thành hàng riêng (xem cuối CSS). */
        .m-title { display: grid; grid-template-columns: auto auto; grid-template-areas: "t1 num" "t2 num"; justify-content: center; align-items: center; column-gap: 2mm;
                   padding: .3mm 0; border-bottom: 1px solid #000; }
        .m-title span { font-size: 12px; font-weight: 700; text-align: right; line-height: 1.15; }
        .m-t1 { grid-area: t1; align-self: end; }
        .m-t2 { grid-area: t2; align-self: start; }
        .m-title b { grid-area: num; font-size: 58px; line-height: 1; }
        /* 3 cột 1fr | auto | 1fr: mã nước và số kiện nằm đúng giữa nhãn, thẳng với Ref no. */
        /* QR cách đường kẻ trên / dưới 2 mm (19/11/2026, trước 0,4 mm sát khung). */
        .m-dest { display: grid; grid-template-columns: 1fr auto 1fr; align-items: center; padding: 2mm 1.5mm; border-bottom: 1px solid #000; }
        /* QR kiện 29mm (10/11/2026) làm mã nước trông sát QR → dịch sang phải 6mm cho cân giữa khoảng trắng bên phải. */
        .m-dest-txt { text-align: center; position: relative; left: 6mm; }
        /* QR kiện như hệ thống cũ (10/11/2026): khung 110px ≈ 29mm, mã 85px ≈ 22,5mm không viền trắng trong mã — lề trắng 3,25mm do khung tạo. */
        .m-dest .qr-frame { justify-self: start; margin-left: 2mm; }
        /* 19/11/2026 thu khung 29 → 24 mm (mã ≈ 18,6 mm), giữ tỉ lệ lề trắng như cũ. */
        .m-dest .qr-frame { width: 24mm; height: 24mm; padding: 2.7mm; }
        .m-dest .qr-frame::before, .m-dest .qr-frame::after { width: 5.5mm; }
        .mark .awb .barcode { height: calc(8mm + 2px); }
        .mark .foot-awb { width: 36mm; }
        .mark .foot-awb .barcode { height: 9mm; }
        .m-dest-lbl { font-weight: 700; font-size: 12px; }
        .m-dest-code { font-size: 56px; font-weight: 700; line-height: 1; }
        .m-pcs { display: grid; grid-template-columns: 1fr auto 1fr; align-items: center; padding: .5mm 1.5mm; font-size: 15px; font-weight: 700; border-bottom: 1px solid #000; }
        .m-pcs i { padding-left: 1.5mm; }
        /* Số kiện thẳng cột với mã nước đến (cùng dịch phải 6mm, 10/11/2026). */
        .m-pcs b { font-size: 32px; line-height: 1; text-align: center; word-spacing: 2mm; position: relative; left: 6mm; }
        /* Mã vạch kiện, G.W, DIM cùng 1 hàng */
        .m-wd { font-size: 12px; white-space: nowrap; }
        .m-wd b { font-size: 16px; }
        .m-wd.sm { font-size: 8px; }
        .m-wd.sm b { font-size: 10px; }
        .m-foot { position: relative; display: flex; justify-content: space-between; align-items: center; gap: 2mm; padding: 1mm .5mm 0; }
        /* Tên sale nằm ngay trên dòng DIM, canh phải (10/11/2026). */
        .m-wd { position: relative; }
        .m-sale { position: absolute; bottom: 100%; right: 0; margin-bottom: .3mm; font-size: 8px; font-weight: 700; }
        /* Chân nhãn (mã vạch, ngày) nằm ngay dưới khung, không đẩy xuống đáy (10/11/2026); ẩn Sender thì chữ người nhận to hơn cho dễ đọc. */
        .no-sender .mark .party { font-size: 14px; line-height: 1.3; }
        /* Ngày sát chân nhãn (line-height 1.1): địa chỉ 3 dòng + hiện người gửi vẫn vừa khổ A6. */
        .m-date { text-align: center; font-size: 18px; font-weight: 700; line-height: 1.1; margin-top: .3mm; }
        @media print {
          /* Máy in nhiệt / đen trắng: hình đầu chuyển xám đậm để logo xanh không bị mất. */
          .head-img { filter: grayscale(1) contrast(1.3); }
          body { background: #fff; }
          .toolbar { display: none; }
          /* Căn nhãn giữa trang: khổ giấy khác A6 (vd A4, giấy nhiệt khổ rộng) vẫn nằm chính giữa chiều ngang. */
          .a6 { margin: 0 auto; box-shadow: none; }
        }
        /* Giấy nhiệt 4 × 6 inch (101,6 mm) hẹp hơn A6 105 mm: thu nhỏ nhẹ để không mất viền phải. */
        @media print and (max-width: 104mm) { .a6 { zoom: .96; } }
        """;

    /// <summary>Bố cục nửa tờ A4 khi giấy máy in rộng (A4).</summary>
    private static string A4Css(string root) => $$"""
        /* Giấy A4 ngang: mỗi nhãn đúng khổ A5 (148 × 210 mm = nửa tờ A4) như shipping mark A4 hệ thống cũ (10/11/2026);
           2 nhãn ghép sát nhau vừa tờ A4 ngang, cắt đôi tờ là được 2 nhãn A5. zoom 1.414 (= √2, tỉ lệ A6 → A5) → 148,5 × 209,3 mm, không margin.
           Lề trắng nằm trong nhãn: padding 2 mm × 1,414 ≈ 2,8 mm mỗi cạnh (11/11/2026 người dùng muốn nhãn sát mép hơn; trước 3,5 mm ≈ 5 mm).
           Mỗi tờ đúng 1 dòng, tự sang tờ mới. font-size 0 ở body bỏ khoảng trắng giữa 2 nhãn inline (khoảng trắng làm dòng quá 297 mm).
           Canh trái: 1 nhãn (hoặc nhãn lẻ tờ cuối) nằm đúng nửa trái tờ, không đặt giữa tờ. */
        {{root}} { text-align: left; font-size: 0; }
        {{root}} .a6 { display: inline-flex; vertical-align: top; text-align: left; font-size: 9px; zoom: 1.414; padding: 2mm; margin: 0;
                  break-after: auto; page-break-after: auto; break-inside: avoid; }
        /* Bố cục nửa tờ A4 như mẫu cũ: hàng "SHIPPING MARK" riêng, hàng "HAWB: số bill"; thanh Ref no. / Sender / Consignee nền xám;
           ngày ở đáy nhãn. */
        /* Cụm "HAWB: số bill" canh giữa nhãn như hệ thống cũ (11/11/2026; trước chia đôi 1fr 1fr nên số bill bắt đầu từ giữa, lệch phải). */
        {{root}} .m-title { grid-template-columns: 1fr auto auto 1fr; grid-template-areas: "t1 t1 t1 t1" ". t2 num ."; justify-content: stretch; column-gap: 3mm; padding: 0; }
        {{root}} .m-t1 { text-align: center; font-size: 18px; line-height: 1.1; padding: .3mm 0; border-bottom: 1px solid #000; align-self: stretch; }
        {{root}} .m-t2 { justify-self: end; align-self: center; font-size: 17px; }
        {{root}} .m-title b { justify-self: start; font-size: 40px; padding: 0; }
        /* Giấy A4 (máy in văn phòng, có thể in màu): thanh Ref no. / Sender / Consignee xanh lá như bill A4 và hệ thống cũ, logo giữ màu
           (11/11/2026; trước nền xám + logo xám). Máy in A6 / nhiệt vẫn trắng đen (BaseCss). */
        {{root}} .bar { background: #92d050; color: #000; }
        {{root}} .head-img { filter: none; }
        /* Thêm hàng "SHIPPING MARK" nên thu phần đầu (23 → 20 mm) và số kiện cho vừa nhãn khi địa chỉ 3 dòng + hiện người gửi. */
        {{root}} .head { height: 20mm; }
        {{root}} .head-img { height: 18mm; }
        {{root}} .m-pcs b { font-size: 27px; }
        {{root}} .m-date { margin-top: auto; }
        /* Máy in A4 văn phòng không in sát mép trên / dưới (vùng không in ~3–4 mm) → viền trên / dưới khung bị mất (11/11/2026):
           lề 4,5 mm × 1,414 ≈ 6,4 mm cả 4 cạnh (in thật 11/11/2026: 2,8 mm rồi 4,5 mm vẫn mất viền trái / trên — máy in văn phòng
           chừa lề không in ~5–6 mm). Viền khung 1,5px (× zoom ≈ 2px) — 1px phóng to dễ mất nét khi in. */
        {{root}} .a6 { padding: 4.5mm; }
        /* Chữ người gửi / người nhận khổ A4 nhỏ hơn A6 (11/11/2026, người dùng: nhãn A4 phóng 1,414 nên chữ quá to): 11,5 → 10px,
           ẩn người gửi 14 → 12px. */
        {{root}} .mark .party { font-size: 10px; }
        {{root}}.no-sender .mark .party { font-size: 12px; }
        {{root}} .box, {{root}} .box * { border-width: 1.5px; }

        """;
}
