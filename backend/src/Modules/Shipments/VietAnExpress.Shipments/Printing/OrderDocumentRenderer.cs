using System.Globalization;
using System.Net;
using System.Text;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Dựng trang HTML để in bill A4, invoice, công văn cam kết, nhãn A6. Hàm thuần — có test.
/// Mọi dữ liệu đơn đều được HtmlEncode (dữ liệu do khách nhập). Trang hiện mẫu để xem trước, bấm nút "In" mới mở hộp thoại in (05/11/2026 — trước tự in khi tải xong).
/// </summary>
internal static class OrderDocumentRenderer
{
    /// <summary>
    /// In nhiều loại chứng từ 1 lần: 1 loại → trang in như cũ. Từ 2 loại (14/11/2026 người dùng chốt) → xem và in THEO TỪNG ĐƠN:
    /// đơn 1 vận đơn → shipping mark → invoice → CVCK, rồi mới tới đơn 2… — 1 tài liệu, mỗi phần giữ khổ giấy riêng (trang in có tên,
    /// <see cref="ByOrder"/>), nút "In lần lượt tất cả" in theo thứ tự đó (mark 2 nhãn / tờ A4).
    /// Các nút như cũ (người dùng 14/11/2026: chỉ sắp lại theo từng đơn): nút in riêng từng loại vẫn in mẫu như cũ (khung ẩn) —
    /// "In Shipping mark" tự dàn theo khổ giấy máy in (máy in nhãn riêng).
    /// </summary>
    public static string RenderMany(IReadOnlyList<string> requested, IReadOnlyList<OrderPrintModel> orders, CompanyInfo company, DateTime printedAtVn)
    {
        // Đơn chứng từ (DOC) không có invoice: bỏ khỏi bản in invoice; loại nào không còn đơn thì bỏ luôn loại đó.
        var docs = requested.Where(d => For(d, orders).Count > 0).ToList();
        if (docs.Count == 0) return NothingToPrint(requested, orders);
        if (docs.Count == 1) return Render(docs[0], For(docs[0], orders), company, printedAtVn);

        // Khung 0: theo từng đơn (hiện ra để xem, nút "In lần lượt tất cả"). Các khung sau ẩn — nút in riêng từng loại như cũ.
        var frames = new List<(string Button, string Html)>
        {
            ("In lần lượt tất cả", ByOrder(docs, orders, company, printedAtVn, marks: true))
        };
        frames.AddRange(docs.Select(d => ($"In {Title(d)}", Render(d, For(d, orders), company, printedAtVn, embed: true))));

        var buttons = new StringBuilder();
        var hidden = new StringBuilder();
        for (var i = 0; i < frames.Count; i++)
        {
            buttons.Append(CultureInfo.InvariantCulture,
                $"<button type=\"button\"{(i == 0 ? "" : " class=\"ghost\"")} data-print-frame=\"{i}\">{H(frames[i].Button)}</button>");
            if (i > 0)
                hidden.Append(CultureInfo.InvariantCulture, $"<iframe class=\"off\" tabindex=\"-1\" aria-hidden=\"true\" title=\"{H(frames[i].Button)}\" srcdoc=\"{Attr(frames[i].Html)}\"></iframe>");
        }

        return $$"""
            <!doctype html>
            <html lang="vi" translate="no" class="notranslate">
            <head>
            <meta charset="utf-8"><meta name="google" content="notranslate">{{LightOnly}}
            <title>{{H(FileTitle(orders))}}</title>
            <style>{{BundleCss}}</style>
            </head>
            <body>
            <div class="toolbar">
              <strong>Chứng từ</strong> · {{orders.Count}} đơn · {{docs.Count}} loại
              {{buttons}}
              {{(docs.Any(PrintDocs.HasShippingMark) ? SenderToggle : "")}}
              <span class="hint">Xem mẫu bên dưới rồi bấm In — xếp theo từng đơn: vận đơn → shipping mark → invoice rồi tới đơn sau. Tắt "Headers and footers" trong hộp thoại in.</span>
            </div>
            <section class="doc"><iframe title="Chứng từ theo từng đơn" srcdoc="{{Attr(frames[0].Html)}}"></iframe></section>
            {{hidden}}
            <script>{{BundleScript}}</script>
            </body>
            </html>
            """;
    }

    /// <summary>Thứ tự trong 1 đơn khi in theo từng đơn: vận đơn (kèm mark) → shipping mark → invoice → CVCK (người dùng 14/11/2026: "A4, A6, invoice").</summary>
    private static int OrderInBill(string doc) => doc switch
    {
        _ when PrintDocs.IsBillA4(doc) => 0,
        PrintDocs.LabelA6 => 1,
        PrintDocs.Invoice => 2,
        _ => 3
    };

    /// <summary>
    /// 1 tài liệu in theo từng đơn: mỗi phần nằm trong khung riêng (.d-bill / .d-inv / .d-cvck) với CSS gốc của mẫu đó gói trong khung
    /// (<see cref="CssScope"/>) và trang in có tên giữ đúng khổ giấy: bill A4 ngang lề 5 mm, mark A4 ngang lề 0, invoice A4 dọc lề 10 mm,
    /// CVCK A4 dọc lề 25,4 mm. Shipping mark ở đây là bố cục 2 nhãn / tờ A4 như mark in kèm bill; vận đơn đã kèm mark thì không in mark lần 2.
    /// <paramref name="marks"/> = false: bỏ mọi shipping mark (máy in nhãn in riêng). Hàm thuần — có test.
    /// </summary>
    internal static string ByOrder(IReadOnlyList<string> docs, IReadOnlyList<OrderPrintModel> orders, CompanyInfo company, DateTime printedAtVn, bool marks)
    {
        var sorted = docs.OrderBy(OrderInBill).ToList();
        var billWithMarks = marks && sorted.Any(d => d is PrintDocs.BillA4 or PrintDocs.BillA4NoShipperCopy);
        var body = new StringBuilder();
        foreach (var o in orders)
        {
            var parts = new StringBuilder();
            foreach (var doc in sorted)
            {
                if (For(doc, [o]).Count == 0) continue;
                parts.Append(doc switch
                {
                    PrintDocs.BillA4 => $"<div class=\"d-bill\">{BillA4.Render(o, company, printedAtVn, marks: marks)}</div>",
                    PrintDocs.BillA4NoShipperCopy => $"<div class=\"d-bill\">{BillA4.Render(o, company, printedAtVn, shipperCopy: false, marks: marks)}</div>",
                    PrintDocs.BillA4SlipsOnly => $"<div class=\"d-bill\">{BillA4.Render(o, company, printedAtVn, shipperCopy: false, marks: false)}</div>",
                    PrintDocs.LabelA6 => marks && !billWithMarks ? $"<div class=\"d-bill\">{BillA4.MarksOnly(o, company, printedAtVn)}</div>" : "",
                    PrintDocs.Invoice => $"<div class=\"d-inv\">{CommercialInvoice.Render(o)}</div>",
                    _ => $"<div class=\"d-cvck\">{CommitmentLetter.Render(o, printedAtVn)}</div>"
                });
            }
            if (parts.Length > 0) body.Append(CultureInfo.InvariantCulture, $"<h2 class=\"order-head\">Đơn {H(o.Bill)}</h2>").Append(parts);
        }

        var copyImage = docs.Any(d => PrintDocs.IsBillA4(d) || d == PrintDocs.LabelA6) ? $"<script src=\"{CopyImageScript}\"></script>" : "";
        return $$"""
            <!doctype html>
            <html lang="vi" translate="no" class="notranslate">
            <head>
            <meta charset="utf-8"><meta name="google" content="notranslate">{{LightOnly}}
            <title>{{H(FileTitle(orders))}}</title>
            <style>{{ByOrderCss.Value}}</style>
            </head>
            <body>
            {{body}}
            {{copyImage}}
            </body>
            </html>
            """;
    }

    /// <summary>
    /// CSS trang theo từng đơn. "body" của mỗi mẫu thành "div.d-…" (hơn 1 thẻ như gốc). Mỗi khung sang tờ mới; khổ giấy theo trang in có tên
    /// (bill dùng trang mặc định, mark dùng trang "marks" có sẵn trong CSS bill).
    /// </summary>
    private static readonly Lazy<string> ByOrderCss = new(() =>
        """
        @page { size: A4 landscape; margin: 5mm; }
        @page marks { size: 297mm 210mm; margin: 0; }
        @page inv { size: A4; margin: 10mm; }
        @page cvck { size: A4; margin: 25.4mm; }
        body { margin: 0; background: #e9ece9; }
        .order-head { margin: 24px auto 0; max-width: 297mm; padding: 6px 10px; font: 700 15px "Times New Roman", Times, serif; color: #1e6b2c; border-bottom: 2px solid #1e6b2c; }
        .d-bill, .d-inv, .d-cvck { display: block; break-before: page; page-break-before: always; }
        .d-inv { page: inv; }
        .d-cvck { page: cvck; }
        @media print { body { background: #fff; } .order-head { display: none; } }

        """ +
        CssScope.Prefix(BillA4.Css, ".d-bill", "div.d-bill") +
        CssScope.Prefix(A4Css + CommercialInvoice.Css, ".d-inv", "div.d-inv") +
        CssScope.Prefix(A4Css + CommitmentLetter.Css, ".d-cvck", "div.d-cvck"));

    /// <summary>
    /// Script của trang in (1 loại): nút "In" (không tự in — khách xem mẫu trước). Viết 1 dòng, không dùng onclick inline — trang in được ghi vào portal
    /// (PrintPage document.write) nên chịu CSP của portal: script inline chỉ chạy khi mã băm nằm trong script-src (<see cref="ScriptHashes"/>).
    /// </summary>
    internal const string SingleScript =
        "document.querySelectorAll('[data-print]').forEach(function (b) { b.addEventListener('click', function () { window.print(); }); }); " +
        "document.querySelectorAll('[data-toggle-sender]').forEach(function (b) { b.addEventListener('click', function () { b.setAttribute('aria-pressed', document.body.classList.toggle('no-sender')); }); });";

    /// <summary>
    /// Nút ẩn / hiện mục người gửi trên shipping mark (như nút Show/Hide Sender của hệ thống cũ) — bấm lại để hiện. Có ở trang nhãn A6
    /// và trang bill A4 (in kèm shipping mark, 11/11/2026; chỉ ẩn trên nhãn, liên bill giữ nguyên).
    /// </summary>
    /// <summary>
    /// Trang in chỉ dùng màu sáng (16/12/2026): máy một số khách bật Chrome Auto Dark / tiện ích Dark Reader / Windows tương phản cao
    /// đổi nền trắng thành đen, chữ sáng → bill in ra khung đen, mất chữ (ảnh, QR vẫn trắng). Khai báo để các chế độ này bỏ qua trang in.
    /// </summary>
    private const string LightOnly =
        "<meta name=\"color-scheme\" content=\"only light\"><meta name=\"darkreader-lock\">" +
        "<style>:root{color-scheme:only light;forced-color-adjust:none}html,body{background:#fff}</style>";

    private const string SenderToggle = "<button type=\"button\" class=\"ghost\" data-toggle-sender aria-pressed=\"false\">Ẩn / hiện người gửi</button>";

    /// <summary>
    /// Script của trang gộp nhiều loại: khung xem tự giãn, mỗi nút in 1 khung (data-print-frame = số thứ tự khung: 0 = theo từng đơn).
    /// Ẩn / hiện người gửi: gắn class no-sender cho body và mọi khung .d-bill (CSS bill gói trong khung đọc "div.d-bill.no-sender").
    /// </summary>
    internal const string BundleScript =
        "var frames = Array.prototype.slice.call(document.querySelectorAll('iframe')); " +
        "function fit(f) { try { f.style.height = f.contentDocument.documentElement.scrollHeight + 'px'; } catch (e) {} } " +
        "frames.forEach(function (f) { f.addEventListener('load', function () { fit(f); }); }); " +
        "document.querySelectorAll('[data-print-frame]').forEach(function (b) { b.addEventListener('click', function () { var w = frames[+b.getAttribute('data-print-frame')].contentWindow; w.focus(); w.print(); }); }); " +
        "document.querySelectorAll('[data-toggle-sender]').forEach(function (b) { b.addEventListener('click', function () { var on = b.getAttribute('aria-pressed') !== 'true'; b.setAttribute('aria-pressed', on); " +
        "frames.forEach(function (f) { try { var d = f.contentDocument; d.body.classList.toggle('no-sender', on); d.querySelectorAll('.d-bill').forEach(function (e) { e.classList.toggle('no-sender', on); }); fit(f); } catch (e) {} }); }); }); " +
        "window.addEventListener('load', function () { frames.forEach(fit); });";

    /// <summary>
    /// Mã băm CSP ('sha256-…') của 2 script trên — phải có trong script-src của frontend (backend/scripts/iis/frontend.web.config) và
    /// <c>SecurityHeaders.PortalCsp</c> của API. Sửa script thì test báo lệch → chép mã băm mới sang 2 chỗ đó.
    /// </summary>
    internal static IReadOnlyList<string> ScriptHashes { get; } =
        [CspHash(SingleScript), CspHash(BundleScript)];

    internal static string CspHash(string script) =>
        $"'sha256-{Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(script)))}'";

    /// <summary>
    /// Đơn in được cho loại chứng từ: invoice bỏ đơn chứng từ (DOC). Đơn hàng hóa chưa khai invoice vẫn in được — bảng hàng trống để ghi tay
    /// (11/11/2026); "In &amp; cấp bill" ở trang Đơn nháp tự không xin invoice cho nháp chưa khai dòng hàng (web drafts/useIssueAndPrint).
    /// Hàm thuần — có test.
    /// </summary>
    public static IReadOnlyList<OrderPrintModel> For(string doc, IReadOnlyList<OrderPrintModel> orders) =>
        doc == PrintDocs.Invoice ? orders.Where(o => !LegacyDocumentRule.Matches(o.Order.GoodsName)).ToList() : orders;

    /// <summary>Chỉ chọn invoice cho đơn chứng từ → trang báo không có gì để in (không mở hộp thoại in trống).</summary>
    private static string NothingToPrint(IReadOnlyList<string> docs, IReadOnlyList<OrderPrintModel> orders)
    {
        var bills = string.Join(", ", orders.Select(o => o.Bill));
        var what = string.Join(", ", docs.Select(Title));
        return $$"""
            <!doctype html>
            <html lang="vi" translate="no" class="notranslate">
            <head><meta charset="utf-8"><meta name="google" content="notranslate">{{LightOnly}}<title>{{H(FileTitle(orders, docs.Count == 1 ? docs[0] : null))}}</title><style>{{BundleCss}}</style></head>
            <body>
            <div class="toolbar"><strong>{{H(what)}}</strong> · {{H(bills)}}</div>
            <p style="margin: 24px; font-size: 15px;">Đơn chứng từ (DOC) không có invoice — không có gì để in.</p>
            </body>
            </html>
            """;
    }

    /// <param name="embed">true = nằm trong trang gộp nhiều loại: bỏ thanh công cụ và lệnh tự in (trang gộp điều khiển việc in).</param>
    public static string Render(string doc, IReadOnlyList<OrderPrintModel> orders, CompanyInfo company, DateTime printedAtVn, bool embed = false)
    {
        var title = Title(doc);

        var pages = new StringBuilder();
        foreach (var o in orders)
        {
            pages.Append(doc switch
            {
                PrintDocs.BillA4 => BillA4.Render(o, company, printedAtVn),
                PrintDocs.BillA4NoShipperCopy => BillA4.Render(o, company, printedAtVn, shipperCopy: false),
                PrintDocs.BillA4SlipsOnly => BillA4.Render(o, company, printedAtVn, shipperCopy: false, marks: false),
                PrintDocs.Invoice => CommercialInvoice.Render(o),
                PrintDocs.Cvck => CommitmentLetter.Render(o, printedAtVn),
                _ => LabelA6.Render(o, company, printedAtVn)
            });
        }

        var label = doc == PrintDocs.LabelA6;
        var toolbar = embed ? "" :
            $"<div class=\"toolbar\"><strong>{H(title)}</strong> · {orders.Count} đơn " +
            "<button type=\"button\" data-print>In</button>" + (PrintDocs.HasShippingMark(doc) ? SenderToggle : "") +
            (label
                ? "<span class=\"hint\">Xem mẫu rồi bấm In. Nhãn tự dàn theo khổ giấy máy in: giấy A6 → 1 nhãn / tờ; giấy A4 → 2 nhãn / tờ A4 ngang. Tắt \"Headers and footers\" trong hộp thoại in.</span></div>"
                : $"<span class=\"hint\">Xem mẫu rồi bấm In. Chọn khổ giấy {H(Paper(doc))}, tắt \"Headers and footers\" trong hộp thoại in.</span></div>");
        var autoPrint = embed ? "" :
            $"<script>{SingleScript}</script>";
        // Bill A4 / nhãn A6: nút copy ảnh theo trang / liên — file tĩnh của portal (CSP script-src 'self', không cần mã băm),
        // có cả trong khung của trang gộp (srcdoc dùng địa chỉ trang cha). Xem web/public/print-copy.js.
        var copyImage = PrintDocs.IsBillA4(doc) || doc == PrintDocs.LabelA6 ? $"<script src=\"{CopyImageScript}\"></script>" : "";
        return $$"""
            <!doctype html>
            <html lang="vi" translate="no" class="notranslate">
            <head>
            <meta charset="utf-8"><meta name="google" content="notranslate">{{LightOnly}}
            <title>{{H(FileTitle(orders, doc))}}</title>
            <style>{{Css(doc)}}</style>
            </head>
            <body>
            {{toolbar}}
            {{pages}}
            {{autoPrint}}
            {{copyImage}}
            </body>
            </html>
            """;
    }

    /// <summary>Script copy ảnh bill / nhãn (web/public/print-copy.js) — đường dẫn tuyệt đối vì tab in nằm ở /print/:job.</summary>
    internal const string CopyImageScript = "/print-copy.js";

    /// <summary>Số bill tối đa ghi trong tên file; in nhiều hơn thì ghi "+n".</summary>
    private const int FileTitleBills = 3;

    /// <summary>
    /// Tiêu đề trang in = tên file gợi ý khi "Lưu thành PDF" (10/11/2026): "billonline_vietanexpress_6010860_invoice" — kèm loại chứng từ
    /// (billa4 / invoice / cvck / shippingmark) để khỏi nhầm giữa các file; nhiều đơn: "billonline_vietanexpress_6010860_6010859_6010858+2_invoice";
    /// trang gộp nhiều loại không kèm loại (mỗi khung in theo tiêu đề riêng của loại đó). Hàm thuần — có test.
    /// </summary>
    public static string FileTitle(IReadOnlyList<OrderPrintModel> orders, string? doc = null)
    {
        var bills = orders.Select(o => o.Bill?.Trim()).Where(b => !string.IsNullOrEmpty(b)).Distinct().ToList();
        var shown = string.Join("_", bills.Take(FileTitleBills));
        var more = bills.Count > FileTitleBills ? $"+{bills.Count - FileTitleBills}" : "";
        var kind = doc switch
        {
            PrintDocs.BillA4 => "billa4",
            PrintDocs.BillA4NoShipperCopy => "billa4_lien23",
            PrintDocs.BillA4SlipsOnly => "billa4_lien23_khongmark",
            PrintDocs.Invoice => "invoice",
            PrintDocs.Cvck => "cvck",
            PrintDocs.LabelA6 => "shippingmark",
            _ => ""
        };
        return string.Join("_", new[] { "billonline_vietanexpress", shown + more, kind }.Where(x => x.Length > 0));
    }

    private static string H(string? value) => WebUtility.HtmlEncode(value?.Trim() ?? "");

    /// <summary>Đặt cả trang HTML vào thuộc tính srcdoc: chỉ cần thoát &amp; và dấu ngoặc kép.</summary>
    private static string Attr(string html) => html.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal);

    private static string Title(string doc) => doc switch
    {
        PrintDocs.BillA4 => "Vận đơn",
        PrintDocs.BillA4NoShipperCopy => "Vận đơn liên 2-3 + shipping mark",
        PrintDocs.BillA4SlipsOnly => "Vận đơn liên 2-3",
        PrintDocs.Invoice => "Commercial invoice",
        PrintDocs.Cvck => "Công văn cam kết",
        PrintDocs.LabelA6 => "Shipping mark",
        _ => throw new ArgumentOutOfRangeException(nameof(doc), doc, null)
    };

    private static string Paper(string doc) => doc switch
    {
        PrintDocs.LabelA6 => "A6 hoặc A4 — tự dàn theo khổ giấy máy in",
        _ when PrintDocs.IsBillA4(doc) => "A4 ngang (landscape)",
        _ => "A4"
    };

    /// <summary>Trang gộp: thanh công cụ + mỗi loại chứng từ 1 khung xem trước.</summary>
    private const string BundleCss = """
        * { box-sizing: border-box; }
        body { margin: 0; font-family: "Times New Roman", Times, serif; font-size: 13px; color: #111; background: #e9ece9; }
        .toolbar { position: sticky; top: 0; display: flex; flex-wrap: wrap; gap: 8px 12px; align-items: center; padding: 10px 16px; background: #1e6b2c; color: #fff; z-index: 1; }
        .toolbar button { padding: 6px 14px; border: 0; border-radius: 6px; background: #fff; color: #1e6b2c; font-weight: 700; cursor: pointer; }
        .toolbar button.ghost { background: transparent; color: #fff; border: 1px solid rgba(255,255,255,.6); font-weight: 600; }
        .toolbar .hint { opacity: .85; font-size: 12px; }
        .doc { margin: 16px auto; max-width: 1180px; padding: 0 16px; }
        .doc h2 { margin: 0 0 6px; font-size: 15px; }
        .doc h2 small { font-weight: 400; color: #555; font-size: 12px; }
        .doc iframe { display: block; width: 100%; height: 900px; border: 1px solid #c8cfc9; border-radius: 8px; background: #e9ece9; }
        /* Khung chỉ để in từng loại: nằm ngoài màn hình (display: none thì trình duyệt không in được khung). */
        iframe.off { position: absolute; left: -10000px; top: 0; width: 1180px; height: 600px; border: 0; }
        """;

    /// <summary>Bill A4 và nhãn A6 có CSS riêng; invoice / CVCK dùng khung trang A4 dọc chung + CSS riêng của từng mẫu.</summary>
    private static string Css(string doc) => doc switch
    {
        _ when PrintDocs.IsBillA4(doc) => BillA4.Css,
        PrintDocs.LabelA6 => LabelA6.Css,
        PrintDocs.Invoice => A4Css + CommercialInvoice.Css,
        _ => A4Css + CommitmentLetter.Css
    };

    private const string A4Css = """
        /* Lề in 2,54 cm 4 cạnh như Word cho invoice / CVCK (12 mm cũ sát mép giấy); khung xem trên màn hình cùng lề. */
        @page { size: A4; margin: 25.4mm; }
        * { box-sizing: border-box; }
        body { margin: 0; font-family: "Times New Roman", Times, serif; font-size: 12px; color: #111; background: #e9ece9; }
        .toolbar { position: sticky; top: 0; display: flex; gap: 12px; align-items: center; padding: 10px 16px; background: #1e6b2c; color: #fff; z-index: 1; }
        .toolbar button { padding: 6px 18px; border: 0; border-radius: 6px; background: #fff; color: #1e6b2c; font-weight: 700; cursor: pointer; }
        .toolbar .hint { opacity: .85; font-size: 12px; }
        .page { background: #fff; margin: 16px auto; padding: 25.4mm; box-shadow: 0 2px 10px rgba(0,0,0,.15); page-break-after: always; break-after: page; }
        .page:last-of-type { page-break-after: auto; break-after: auto; }
        .a4 { width: 210mm; min-height: 297mm; }
        @media print {
          body { background: #fff; }
          .toolbar { display: none; }
          .page { margin: 0; box-shadow: none; }
          .a4 { width: auto; min-height: auto; padding: 0; }
        }
        """;
}
