using ClosedXML.Excel;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class OrderDocumentRendererTests
{
    [Fact]
    public void Tai_khoan_book_bill_cua_sale_bat_dau_bang_ba_dau_bang()
    {
        Assert.True(SalesBookingAccount.Is("=====< Thương HN>"));
        Assert.True(SalesBookingAccount.Is("  ===(Lan Anh - Việt An Hà Nội)"));
        Assert.False(SalesBookingAccount.Is("Hà Mạnh Sơn"));
        Assert.False(SalesBookingAccount.Is("==A"));
        Assert.False(SalesBookingAccount.Is(null));
    }

    [Fact]
    public void QR_van_don_chi_chua_so_bill_cho_CMS_quet()
    {
        // CMS quét nhận đơn đọc số bill thuần từ QR (11/11/2026 trả lại như cũ); link tracking chỉ ở số bill dưới QR.
        var company = new CompanyInfo();
        const string bill = "6179767";
        var svg = BillA4.BillQr(bill);
        var element = System.Xml.Linq.XElement.Parse(svg);
        Assert.Equal("http://beta.vietanexpress.com.vn/tracking/6179767", BillA4.TrackingUrl(company, bill));
        using var data = QRCoder.QRCodeGenerator.GenerateQrCode(bill, QRCoder.QRCodeGenerator.ECCLevel.H);
        var fullSize = data.ModuleMatrix.Count;
        Assert.Equal(new QRCoder.SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", true, QRCoder.SvgQRCode.SizingMode.ViewBoxAttribute), svg);
        Assert.Equal($"0 0 {fullSize} {fullSize}", element.Attribute("viewBox")!.Value);
        Assert.Equal("crispEdges", element.Attribute("shape-rendering")!.Value);
        Assert.All(data.ModuleMatrix.Take(4), row => Assert.All(row.Cast<bool>(), cell => Assert.False(cell))); // vùng trắng 4 module
        Assert.Throws<ArgumentException>(() => BillA4.BillQr(BillA4.TrackingUrl(company, bill)));
        Assert.Throws<ArgumentException>(() => BillA4.BillQr("6179767/1"));
        var output = Environment.GetEnvironmentVariable("VIETAN_PRINT_PREVIEW_DIR");
        if (!string.IsNullOrWhiteSpace(output))
        {
            Directory.CreateDirectory(output);
            var model = new OrderPrintModel(Order(), [new PrintItem("METAL SIGN LOGO", 1, "PCS", 8, null, "Vietnam")], [new PrintPackage(1, 32, 54, 23, 8)]);
            File.WriteAllText(Path.Combine(output, "bill-a4.html"), Render(PrintDocs.BillA4, model));
            File.WriteAllText(Path.Combine(output, "bill-a4-khach-moi.html"), Render(PrintDocs.BillA4, model with { NewCustomer = true }));
            File.WriteAllText(Path.Combine(output, "label-a6.html"), Render(PrintDocs.LabelA6, model));
            File.WriteAllText(Path.Combine(output, "invoice.html"), Render(PrintDocs.Invoice, model));
            File.WriteAllText(Path.Combine(output, "qr.svg"), BillA4.BillQr(model.Bill));
            File.WriteAllText(Path.Combine(output, "qr-expected.txt"), model.Bill);
        }
    }

    [Fact]
    public void Khach_moi_chi_ghi_chu_o_lien_2()
    {
        const string note = "<span class=\"new-cust\">";
        var model = new OrderPrintModel(Order(), []) { NewCustomer = true };
        var bill = Render(PrintDocs.BillA4, model);
        Assert.Equal(1, bill.Split(note).Length - 1);
        Assert.InRange(bill.IndexOf(note, StringComparison.Ordinal), bill.IndexOf("data-slip=\"2\"", StringComparison.Ordinal), bill.IndexOf("data-slip=\"3\"", StringComparison.Ordinal));
        Assert.DoesNotContain(note, Render(PrintDocs.BillA4, model with { NewCustomer = false }));
    }

    [Fact]
    public void Logo_khach_chi_thay_logo_tren_shipping_mark()
    {
        const string logo = "data:image/png;base64,TE9HTw==";
        var html = Render(PrintDocs.LabelA6, new OrderPrintModel(Order(pieces: 2), []) { ShippingMarkLogo = logo });
        Assert.Equal(2, html.Split(logo).Length - 1); // 2 kiện = 2 shipping mark
        Assert.DoesNotContain(logo, Render(PrintDocs.LabelA6, new OrderPrintModel(Order(pieces: 2), [])));
        // Bill A4: liên vận đơn luôn logo Việt An; shipping mark in kèm (11/11/2026) giống mục Shipping mark → logo khách.
        var bill = Render(PrintDocs.BillA4, new OrderPrintModel(Order(pieces: 2), []) { ShippingMarkLogo = logo });
        Assert.Equal(2, bill.Split(logo).Length - 1);
        Assert.Contains(BillA4.HeaderDataUri.Value, bill);
    }

    [Fact]
    public void Nut_an_nguoi_gui_an_luon_logo_shipping_mark()
    {
        // 02/12/2026: nút "Ẩn / hiện người gửi" (class no-sender) ẩn cả logo trên shipping mark — nhãn A6 và shipping mark in kèm bill A4.
        var model = new OrderPrintModel(Order(pieces: 2), []);
        Assert.Contains(".no-sender .mark .head-img { visibility: hidden; }", Render(PrintDocs.LabelA6, model));
        Assert.Contains("body.no-sender .bill-marks .mark .head-img { visibility: hidden; }", Render(PrintDocs.BillA4, model));
    }

    [Fact]
    public void In_ten_NV_kinh_doanh_ho_ten_tren_bill_ten_ngan_tren_shipping_mark()
    {
        var model = new OrderPrintModel(Order(pieces: 2), []) { SalesName = "Thúy Kiều Lê Thúy Kiều (Sale)", SalesShortName = "Thúy Kiều (Sale)" };
        Assert.Contains("NV kinh doanh</i> : Thúy Kiều Lê Thúy Kiều (Sale)", System.Net.WebUtility.HtmlDecode(Render(PrintDocs.BillA4, model)));
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.LabelA6, model));
        Assert.Equal(2, html.Split("[Thúy Kiều (Sale)]").Length - 1);
        Assert.DoesNotContain("class=\"m-sale\"", Render(PrintDocs.LabelA6, new OrderPrintModel(Order(pieces: 2), [])));
    }

    [Fact]
    public void QR_van_don_la_so_bill_QR_shipping_mark_co_so_kien()
    {
        var order = Order(pieces: 2);
        var bill = order.OrderNumber!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        static List<string> Qrs(string html) => System.Text.RegularExpressions.Regex.Matches(html, "<div class=\"qr-frame\">(.*?)</div>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Select(g => g.Groups[1].Value).ToList();
        // Bill A4 (11/11/2026): liên 1 QR link tracking (khách quét điện thoại), liên 2-3 QR số bill (CMS quét nhận đơn),
        // rồi shipping mark in kèm — QR kiện như mục Shipping mark.
        Assert.Equal([BillA4.TrackingQr(Company, bill), BillA4.BillQr(bill), BillA4.BillQr(bill), BillA4.PieceQr(bill, 1, false), BillA4.PieceQr(bill, 2, false)],
            Qrs(Render(PrintDocs.BillA4, new OrderPrintModel(order, []))));
        // Bill A4 bỏ liên 1 (In hàng loạt): chỉ còn liên 2-3 → toàn QR số bill cho CMS.
        Assert.Equal([BillA4.BillQr(bill), BillA4.BillQr(bill)], Qrs(Render(PrintDocs.BillA4NoShipperCopy, new OrderPrintModel(order, []))).Take(2));
        // Shipping mark: QR kiện không viền trắng trong mã (khung tạo lề trắng, mã to như hệ thống cũ).
        Assert.Equal([BillA4.PieceQr(bill, 1, false), BillA4.PieceQr(bill, 2, false)], Qrs(Render(PrintDocs.LabelA6, new OrderPrintModel(order, []))));
    }

    [Fact]
    public void Bill_A4_in_kem_shipping_mark_giong_muc_shipping_mark()
    {
        var model = new OrderPrintModel(Order(pieces: 3), []);
        var bill = Render(PrintDocs.BillA4, model);
        var marks = LabelA6.Marks(model, Company, Now);
        // 3 kiện → 2 tờ A4: nhãn 1 + 2, nhãn 3 (nửa trái) — đúng nhãn của mục Shipping mark.
        Assert.Contains($"<div class=\"bill-marks\"><div class=\"mark-sheet\">{marks[0]}{marks[1]}</div><div class=\"mark-sheet\">{marks[2]}</div></div>", bill);
        Assert.Equal(3, bill.Split("class=\"page a6 mark\"").Length - 1);
        // CSS nhãn gói trong khung, không đè CSS bill (vd .box của bill vẫn viền 2px).
        Assert.Contains(".bill-marks .box {", bill);
        Assert.Contains("body .bill-marks .m-t1 {", bill);
        Assert.Contains(".box { border: 2px solid #000;", bill);
        Assert.Contains("@page marks { size: 297mm 210mm; margin: 0; }", bill);
        // Nút ẩn / hiện người gửi có cả ở trang bill A4 — chỉ ẩn mục Sender trên shipping mark.
        Assert.Contains("data-toggle-sender", bill);
        Assert.Contains("body.no-sender .bill-marks .sender-part { display: none; }", bill);
    }

    [Fact]
    public void Goi_CSS_vao_khung()
    {
        const string css = """
            @page { margin: 0; }
            /* ghi chú { } */
            body { margin: 0; }
            .a, .b:hover { color: red; }
            body .c { x: 1; }
            @media print and (min-width: 180mm) { body { font-size: 0; } .d::before { y: 2; } }
            """;
        var scoped = CssScope.Prefix(css, ".k");
        Assert.DoesNotContain("@page", scoped);
        Assert.DoesNotContain("ghi chú", scoped);
        Assert.Contains(".k { margin: 0; }", scoped);
        Assert.Contains(".k .a, .k .b:hover { color: red; }", scoped);
        Assert.Contains(".k .c { x: 1; }", scoped);
        Assert.Contains("@media print and (min-width: 180mm) {\n.k { font-size: 0; }\n.k .d::before { y: 2; }\n}", scoped.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void QR_shipping_mark_chua_dung_so_bill_va_so_kien()
    {
        using var data = QRCoder.QRCodeGenerator.GenerateQrCode("6166940/1", QRCoder.QRCodeGenerator.ECCLevel.H);
        var expected = new QRCoder.SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", true, QRCoder.SvgQRCode.SizingMode.ViewBoxAttribute);
        Assert.Equal(expected, BillA4.PieceQr("6166940", 1));
        var noQuiet = new QRCoder.SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", false, QRCoder.SvgQRCode.SizingMode.ViewBoxAttribute);
        Assert.Equal(noQuiet, BillA4.PieceQr("6166940", 1, quietZone: false));
        Assert.Throws<ArgumentException>(() => BillA4.PieceQr("6166940/1", 1));
        Assert.Throws<ArgumentException>(() => BillA4.PieceQr("6166940", 0));
    }

    [Fact]
    public void Ten_file_luu_PDF_la_billonline_vietanexpress_ma_bill_loai_chung_tu()
    {
        static OrderPrintModel M(long n) { var o = Order(); o.OrderNumber = n; return new OrderPrintModel(o, []); }
        Assert.Equal("billonline_vietanexpress_6010860", OrderDocumentRenderer.FileTitle([M(6010860)]));
        Assert.Equal("billonline_vietanexpress_1_2_3+2_invoice", OrderDocumentRenderer.FileTitle([M(1), M(2), M(3), M(4), M(5)], PrintDocs.Invoice));
        // Tiêu đề trang = tên file Chrome gợi ý, kèm loại chứng từ.
        Assert.Contains("<title>billonline_vietanexpress_6010860_billa4</title>", OrderDocumentRenderer.RenderMany([PrintDocs.BillA4], [M(6010860)], Company, Now));
        Assert.Contains("<title>billonline_vietanexpress_6010860_shippingmark</title>", OrderDocumentRenderer.RenderMany([PrintDocs.LabelA6], [M(6010860)], Company, Now));
        Assert.Contains("<title>billonline_vietanexpress_6010860_cvck</title>", OrderDocumentRenderer.RenderMany([PrintDocs.Cvck], [M(6010860)], Company, Now));
        // Trang gộp: trang ngoài không kèm loại, mỗi khung có tiêu đề loại của nó.
        var bundle = OrderDocumentRenderer.RenderMany([PrintDocs.BillA4, PrintDocs.LabelA6], [M(6010860)], Company, Now);
        Assert.Contains("<title>billonline_vietanexpress_6010860</title>", bundle);
        Assert.Contains("billonline_vietanexpress_6010860_shippingmark", bundle);
    }

    [Fact]
    public void Don_chung_tu_khong_in_invoice()
    {
        var docOrder = Order();
        docOrder.GoodsName = "Document";
        var doc = new OrderPrintModel(docOrder, []);
        var pack = new OrderPrintModel(Order(), []);

        Assert.Equal([pack], OrderDocumentRenderer.For(PrintDocs.Invoice, [doc, pack]));
        Assert.Equal(2, OrderDocumentRenderer.For(PrintDocs.BillA4, [doc, pack]).Count);
        // In & cấp bill đơn chứng từ (bill + invoice + nhãn): bỏ invoice, còn 2 loại
        var html = OrderDocumentRenderer.RenderMany([PrintDocs.BillA4, PrintDocs.Invoice, PrintDocs.LabelA6], [doc], Company, Now);
        Assert.Contains("2 loại", html);
        Assert.Contains("không có gì để in", OrderDocumentRenderer.RenderMany([PrintDocs.Invoice], [doc], Company, Now));
    }

    [Fact]
    public void Don_chua_khai_invoice_in_bang_hang_trong()
    {
        // Chưa khai dòng hàng: invoice / CVCK in bảng trống để ghi tay, không tự điền dòng từ tên hàng + giá trị đơn (11/11/2026).
        var model = new OrderPrintModel(Order(), []); // GoodsName "Women dress", GoodsValue 40, không có dòng hàng
        Assert.Equal([model], OrderDocumentRenderer.For(PrintDocs.Invoice, [model]));
        var invoice = Render(PrintDocs.Invoice, model);
        Assert.DoesNotContain("Women dress", invoice);
        Assert.DoesNotContain("40.00", invoice);
        // 13/11/2026: chỉ 2 dòng trống (trước 4) — mỗi trang invoice (thường 2 bản) có đúng 2 dòng trống.
        Assert.Equal(0, (invoice.Split("class=\"blank\"").Length - 1) % CommercialInvoice.BlankRows);
        Assert.Equal(2, CommercialInvoice.BlankRows);
        Assert.DoesNotContain("Women dress", Render(PrintDocs.Cvck, model));
    }

    [Fact]
    public void Bill_A4_bo_lien_1_chi_in_lien_2_3_va_shipping_mark()
    {
        // In hàng loạt, ô "Bỏ liên 1" (11/11/2026): mỗi đơn bỏ tờ liên 1 + điều khoản, giữ liên 2-3 và shipping mark.
        var model = new OrderPrintModel(Order(pieces: 2), []);
        var full = Render(PrintDocs.BillA4, model);
        var short23 = Render(PrintDocs.BillA4NoShipperCopy, model);

        Assert.Contains("data-slip=\"1\"", full);
        Assert.DoesNotContain("data-slip=\"1\"", short23);
        Assert.Contains("data-slip=\"2\"", short23);
        Assert.Contains("data-slip=\"3\"", short23);
        Assert.Equal(2, CountOf(short23, "SHIPPING MARK"));
        Assert.Contains("data-toggle-sender", short23);
        Assert.Contains("_billa4_lien23</title>", short23);
        Assert.Equal([PrintDocs.BillA4NoShipperCopy, PrintDocs.Invoice], PrintDocs.Parse("invoice,bill-a4-23"));
    }

    [Fact]
    public void Bill_A4_chi_lien_2_3_khong_in_lien_1_va_shipping_mark()
    {
        // In hàng loạt, ô "Chỉ liên 2-3" (12/11/2026): mỗi đơn đúng 1 tờ liên 2 + liên 3, không liên 1, không shipping mark.
        var model = new OrderPrintModel(Order(pieces: 2), []);
        var slips = Render(PrintDocs.BillA4SlipsOnly, model);

        Assert.DoesNotContain("data-slip=\"1\"", slips);
        Assert.Contains("data-slip=\"2\"", slips);
        Assert.Contains("data-slip=\"3\"", slips);
        Assert.Equal(0, CountOf(slips, "SHIPPING MARK"));
        Assert.DoesNotContain("data-toggle-sender aria-pressed", slips); // không có nút ẩn người gửi (chỉ dùng cho shipping mark)
        Assert.Contains("_billa4_lien23_khongmark</title>", slips);
        Assert.Equal([PrintDocs.BillA4NoShipperCopy, PrintDocs.BillA4SlipsOnly], PrintDocs.Parse("bill-a4-23-only,bill-a4-23"));
    }

    private static int CountOf(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;

    /// <summary>
    /// Trang in chịu CSP của portal (script-src 'self' + mã băm): không có onclick / script inline nào ngoài 2 script cố định,
    /// và mã băm của chúng khớp danh sách đã khai ở frontend.web.config + SecurityHeaders.PortalCsp (sửa script thì cập nhật 2 chỗ đó).
    /// </summary>
    [Fact]
    public void Trang_in_chi_co_script_da_khai_ma_bam_trong_CSP()
    {
        Assert.Equal(["'sha256-w8woIGdzl9uPpfBu4WtfmBwCX6OQmt4kRwrFvgrXxd4='", "'sha256-w6/TLFsksHtasTC1mFN4sh591JRgsN4gppioQnJ3p44='"],
            OrderDocumentRenderer.ScriptHashes);

        var model = new OrderPrintModel(Order(), []);
        foreach (var html in new[]
                 {
                     OrderDocumentRenderer.RenderMany([PrintDocs.BillA4], [model], Company, Now),
                     OrderDocumentRenderer.RenderMany([PrintDocs.BillA4, PrintDocs.LabelA6], [model], Company, Now)
                 })
        {
            Assert.DoesNotMatch(@"\son[a-z]+\s*=", html); // onclick=, onload=…
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, "<script>(.*?)</script>", System.Text.RegularExpressions.RegexOptions.Singleline))
                Assert.Contains(OrderDocumentRenderer.CspHash(m.Groups[1].Value), OrderDocumentRenderer.ScriptHashes);
        }
    }

    [Fact]
    public void Bill_A4_va_nhan_A6_co_nut_copy_anh_invoice_thi_khong()
    {
        var model = new OrderPrintModel(Order(), []);
        var script = $"<script src=\"{OrderDocumentRenderer.CopyImageScript}\"></script>";
        Assert.Contains(script, OrderDocumentRenderer.RenderMany([PrintDocs.BillA4], [model], Company, Now));
        Assert.Contains(script, OrderDocumentRenderer.RenderMany([PrintDocs.LabelA6], [model], Company, Now));
        Assert.DoesNotContain(script, OrderDocumentRenderer.RenderMany([PrintDocs.Invoice], [model], Company, Now));
    }

    private static readonly CompanyInfo Company = new();
    private static readonly DateTime Now = new(2026, 9, 29, 14, 30, 0);

    private static LegacyOrder Order(int pieces = 2, string consignee = "ACME LTD") => new()
    {
        Id = 1, OrderNumber = 90000001, BillConnect = "4681242285", CustomerBill = "PO-1",
        SenderName = "SCS CO., LTD", SenderPhone = "0909000000", SenderAddress = "14 Sam Sơn",
        ConsigneeName = consignee, ConsigneeCity = "LONDON", ConsigneeCountry = "United Kingdom", ConsigneeAddress1 = "1 King St",
        ServiceName = "DHL|Singapore", GoodsName = "Women dress", Pieces = pieces, WeightKg = 24, GoodsValue = 40, Currency = "USD",
        ExportReason = "GIFT", CreateDate = new DateTime(2026, 9, 29)
    };

    private static string Render(string doc, OrderPrintModel model) =>
        OrderDocumentRenderer.Render(doc, [model], Company, Now);

    [Fact]
    public void Ngay_gio_nguoi_gui_lay_gio_in_bill()
    {
        Assert.Equal("29/09/2026 14:30", BillA4.SenderDateTime(new DateTime(2026, 9, 29), Now));
        Assert.Equal("29/09/2026 14:30", BillA4.SenderDateTime(null, Now));
        Assert.Equal("25/09/2026 14:30", BillA4.SenderDateTime(new DateTime(2026, 9, 25), Now)); // in lại khác ngày: ngày tạo đơn + giờ in
    }

    [Theory]
    [InlineData(PrintDocs.BillA4)]
    [InlineData(PrintDocs.Invoice)]
    [InlineData(PrintDocs.Cvck)]
    [InlineData(PrintDocs.LabelA6)]
    public void Moi_chung_tu_co_so_van_don_ma_vach_va_tu_mo_hop_thoai_in(string doc)
    {
        var html = Render(doc, new OrderPrintModel(Order(), []));

        Assert.StartsWith("<!doctype html>", html);
        Assert.Contains("90000001", html);
        Assert.Contains("window.print()", html);
        if (doc != PrintDocs.Cvck) Assert.Contains("<svg", html);
    }

    [Fact]
    public void Du_lieu_khach_nhap_duoc_escape_HTML()
    {
        var html = Render(PrintDocs.BillA4, new OrderPrintModel(Order(consignee: "<script>alert(1)</script>"), []));

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
    }

    [Fact]
    public void Bill_A4_ngang_moi_don_2_trang_3_lien_va_dieu_khoan()
    {
        var o = Order();
        o.ConsigneePhoneCode = "44";
        o.ConsigneePhone = "20 7946 0000";
        var packages = new[] { new PrintPackage(2, 50, 40, 30, 5) };
        var html = Render(PrintDocs.BillA4, new OrderPrintModel(o, [], packages) { ServiceCode = "DHL-SIN" });

        Assert.Contains("size: A4 landscape", html);
        Assert.Equal(2, html.Split("class=\"page sheet\"").Length - 1);
        Assert.Equal(2, html.Split("SHIPPING MARK").Length - 1); // 11/11/2026 in kèm lại shipping mark: 2 kiện = 2 nhãn
        Assert.Contains("29/09/2026 14:30", html); // ô chữ ký người gửi: ngày + giờ in
        Assert.Contains("Liên 1: người gửi lưu", html);
        Assert.Contains("Liên 2: lưu bưu cục gốc", html);
        Assert.Contains("Liên 3: lưu bưu cục Phát", html);
        Assert.Contains("ĐIỀU KHOẢN DỊCH VỤ", html);
        Assert.Contains("DHL-SIN", html); // mã dịch vụ TBaseCode.Option2 dưới số bill như bill cũ
        Assert.Contains("+44 20 7946 0000", html);
        Assert.Contains("40.00 USD", html);
        Assert.Contains("5.0 | 2*(50*40*30)=<b>24.0</b>", html); // TL thực 1 kiện | SL*(D*R*C)=TL quy đổi cả dòng như hệ thống cũ
        Assert.Contains(">10.0<", html);  // G.W = 2 × 5
        Assert.Contains(">24.0<", html);  // Vol.W = 2 × 50×40×30 / 5000
        Assert.Contains("data:image/webp;base64,", html);
        Assert.Contains("viewBox", html); // QR tracking
    }

    [Fact]
    public void Bill_A4_kich_thuoc_lam_tron_len_nua_kg_nhu_he_thong_cu()
    {
        // Mẫu hệ thống cũ: 19.5 | 1*(47*37*32)=11.5 · 13.5 | 1*(46*37*32)=11.0 → G.W 33.0, Vol.W 22.5.
        var html = Render(PrintDocs.BillA4, new OrderPrintModel(Order(), [],
            [new PrintPackage(1, 47, 37, 32, 19.5m), new PrintPackage(1, 46, 37, 32, 13.5m)]));

        Assert.Contains("19.5 | 1*(47*37*32)=<b>11.5</b>", html);
        Assert.Contains("13.5 | 1*(46*37*32)=<b>11.0</b>", html);
        Assert.Contains(">33.0<", html);
        Assert.Contains(">22.5<", html);
        Assert.Equal(11.5m, BillA4.BillVolumeKg(new PrintPackage(1, 47, 37, 32, 0)));
        Assert.Equal(19.5m, BillA4.BillVolumeKg(new PrintPackage(1, 60, 43, 37, 0))); // 19.09 → 19.5
    }

    [Fact]
    public void Bill_A4_qua_6_dong_kien_in_toi_da_10_dong()
    {
        PrintPackage[] Lines(int n) => [.. Enumerable.Range(1, n).Select(i => new PrintPackage(1, 60 + i, 45, 43, 20))];

        var seven = Render(PrintDocs.BillA4, new OrderPrintModel(Order(), [], Lines(7)));
        Assert.Contains("dim-grid compact", seven);
        Assert.Contains("1*(67*45*43)", seven);
        Assert.DoesNotContain("dòng kiện khác", seven);

        var twelve = Render(PrintDocs.BillA4, new OrderPrintModel(Order(), [], Lines(12)));
        Assert.Contains("1*(69*45*43)", twelve);
        Assert.DoesNotContain("1*(70*45*43)", twelve);
        Assert.Contains("… và 3 dòng kiện khác", twelve);

        Assert.DoesNotContain("dim-grid compact", Render(PrintDocs.BillA4, new OrderPrintModel(Order(), [], Lines(6))));
    }


    [Theory]
    [InlineData("Singapore", "SG")]
    [InlineData("United Kingdom", "GB")]
    [InlineData("Vietnam", "VN")]
    [InlineData("us", "US")]
    [InlineData("Korea, South", "KR")]
    [InlineData("Atlantis", "ATLANTIS")]
    public void Ma_nuoc_den_tren_shipping_mark(string country, string expected) =>
        Assert.Equal(expected, BillA4.CountryCode(country));

    [Fact]
    public void Ma_nuoc_den_tra_bang_Countries_theo_ID_roi_theo_ten()
    {
        IReadOnlyList<VietAnExpress.Shipments.OrderData.LegacyCountryRow> countries =
            [new(197, "KR", "Korea, South"), new(99, "IN", "India"), new(5, null, "Unknown")];
        Assert.Equal("KR", VietAnExpress.Shipments.OrderData.LegacyCountryLookup.CodeOf(countries, 197, "bất kỳ"));
        Assert.Equal("IN", VietAnExpress.Shipments.OrderData.LegacyCountryLookup.CodeOf(countries, null, " india "));
        Assert.Equal("KR", VietAnExpress.Shipments.OrderData.LegacyCountryLookup.CodeOf(countries, 5, "Korea, South"));
        Assert.Null(VietAnExpress.Shipments.OrderData.LegacyCountryLookup.CodeOf(countries, null, "Atlantis"));
    }

    [Fact]
    public void Don_portal_ghi_ten_nuoc_theo_bang_Countries_cho_PM_CMS_nhan()
    {
        // 20/11/2026: portal ghi "South Korea" (danh sách nước quốc tế) → PM / CMS không nhận, bắt nhập lại.
        IReadOnlyList<VietAnExpress.Shipments.OrderData.LegacyCountryRow> countries =
            [new(197, "KR", "Korea, South"), new(156, "KP", "Korea, North")];
        var kr = VietAnExpress.Shipments.OrderData.LegacyCountryLookup.Find(countries, "KR", "South Korea");
        Assert.Equal((197, "Korea, South"), (kr!.Id, kr.Name));
        var order = VietAnExpress.Shipments.OrderData.LegacyOrderFactory.FromPayload(
            new OrderPayload { Receiver = new() { Country = "South Korea" } }, new(1, "Test", null, null, null), 1, new DateTime(2026, 11, 20), kr.Id, kr.Name);
        Assert.Equal("Korea, South", order.ConsigneeCountry);
        Assert.Equal(197, order.ConsigneeCountryId);
        // Không tra được (thiếu bảng / mã lạ) → giữ tên khách chọn.
        Assert.Equal("Atlantis", VietAnExpress.Shipments.OrderData.LegacyOrderFactory.FromPayload(
            new OrderPayload { Receiver = new() { Country = "Atlantis" } }, new(1, "Test", null, null, null), 1, new DateTime(2026, 11, 20)).ConsigneeCountry);
    }

    [Fact]
    public void Moi_kien_mot_shipping_mark()
    {
        var list = BillA4.PieceList([new PrintPackage(2, 40, 30, 20, 4), new PrintPackage(1, 10, 10, 10, 1)], 0);
        Assert.Equal(3, list.Count);
        Assert.Equal(4, list[1]!.WeightKg);
        Assert.Equal(1, list[2]!.WeightKg);
        Assert.Equal(3, BillA4.PieceList([], 3).Count(p => p is null));
    }

    [Theory]
    [InlineData("65", "65 453778", "+65 65 453778")]
    [InlineData("+1", "+1 555 0100", "+1 555 0100")]
    [InlineData("", "0909", "0909")]
    public void So_dien_thoai_nguoi_nhan_kem_ma_nuoc(string code, string phone, string expected) =>
        Assert.Equal(expected, BillA4.PhoneWithCode(code, phone));

    [Fact]
    public void Dia_chi_nguoi_gui_dai_tach_2_dong_o_dau_phay()
    {
        var (l1, l2) = BillA4.SplitAddress("14 Sâm Sơn, Phường 4, Quận Tân Bình, TP. Hồ Chí Minh, Việt Nam");
        Assert.Equal("14 Sâm Sơn, Phường 4, Quận Tân Bình", l1);
        Assert.Equal("TP. Hồ Chí Minh, Việt Nam", l2);
        Assert.Equal(("Ngắn", ""), BillA4.SplitAddress("Ngắn"));
    }

    [Fact]
    public void Shipping_mark_moi_kien_mot_nhan_khong_kem_trang_van_don()
    {
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.LabelA6, new OrderPrintModel(Order(pieces: 3), [])));

        Assert.DoesNotContain("page a6 slip", html); // bỏ trang vận đơn A6 (10/11/2026)
        Assert.DoesNotContain("Liên 1", html);
        Assert.Equal(3, html.Split("class=\"page a6 mark\"").Length - 1); // 1 shipping mark / kiện
        Assert.Contains("zoom: 1.414", html); // giấy A4: mỗi nhãn đúng khổ A5 (nửa tờ A4)
        Assert.DoesNotContain("dashed", html);
        Assert.Contains("1 / 3", html);
        Assert.Contains("3 / 3", html);
        Assert.Contains("90000001/3", html);
        Assert.Contains("DHL - Singapore", html); // chưa tra danh mục → "Hãng - Hub" như proc in bill cũ
        Assert.Contains("@media print and (min-width: 180mm)", html); // tự dàn theo khổ giấy máy in (A6 / A4)
        Assert.DoesNotContain("size: 105mm 148mm", html);
    }

    [Fact]
    public void Invoice_in_ten_Anh_Viet_nha_san_xuat_va_xuat_xu()
    {
        var items = new[] { new PrintItem("Dried Mango", 2, "Bag", 5, "0804", "Vietnam", "Xoài sấy dẻo", "Vinamit") };
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, new OrderPrintModel(Order(), items)));

        Assert.Contains("Dried Mango/ Xoài sấy dẻo", html);
        Assert.Contains("Vinamit - Country of origin: Vietnam", html);
        Assert.Contains("SHIPPER", html);
        Assert.Contains("CONSIGNEE", html);
        Assert.Contains("Full Description of Goods", html);
    }

    [Fact]
    public void Invoice_theo_mau_he_thong_cu_in_3_ban_kem_ngay_va_cam_ket()
    {
        var items = new[] { new PrintItem("Cinnamon Sticks", 1, "Bag", 2.9m, "0906190000", "Vietnam", "Quế") };
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, new OrderPrintModel(Order(), items)));

        Assert.Equal(CommercialInvoice.Copies, html.Split("class=\"page a4 invoice\"").Length - 1);
        Assert.Contains("Sep 29, 2026", html);
        Assert.Contains("Total Value (in USD)", html);
        Assert.Contains("2.90 USD", html);
        Assert.Contains("Reason for Export: <b>GIFT</b>", html);
        Assert.Contains("<b>SCS CO., LTD</b>", html); // I (name) … certify
        Assert.Contains("Signature/Title/Stamp", html);
    }

    [Fact]
    public void Invoice_in_hinh_thuc_chiu_thue_khi_lenh_in_gui_kem_khong_gui_thi_khong_in()
    {
        var items = new[] { new PrintItem("Dress", 1, "PCS", 20, "6204", "Vietnam") };
        var withDuty = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, new OrderPrintModel(Order(), items) { DutyTerms = "DDP" }));
        Assert.Contains("Terms of delivery: <b>DDP</b> (duties and taxes paid by shipper)", withDuty);

        var without = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, new OrderPrintModel(Order(), items)));
        Assert.DoesNotContain("Terms of delivery", without);
    }

    [Fact]
    public void Invoice_in_shipping_fee_thanh_dong_rieng_va_cong_vao_tong()
    {
        var order = Order();
        order.ShippingFee = 5;
        var items = new[] { new PrintItem("Dress", 2, "PCS", 20, "6204", "Vietnam") };
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, new OrderPrintModel(order, items)));

        Assert.Contains("Shipping fee (in USD)", html);
        Assert.Contains("5.00 USD", html);
        Assert.Contains("45.00 USD", html); // 2 × 20 + 5
    }

    [Fact]
    public void Invoice_khong_khai_shipping_fee_thi_khong_in_dong_phi()
    {
        var html = Render(PrintDocs.Invoice, new OrderPrintModel(Order(), [new PrintItem("Dress", 2, "PCS", 20, null, "Vietnam")]));

        Assert.DoesNotContain("Shipping fee", html);
    }

    [Fact]
    public void Bill_A4_in_shipping_fee_canh_gia_tri_invoice()
    {
        var order = Order();
        order.ShippingFee = 12.5m;

        Assert.Equal("12.50 USD", BillA4.ShippingFee(order));
        Assert.Equal("0.00 USD", BillA4.ShippingFee(Order()));
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.BillA4, new OrderPrintModel(order, [])));
        Assert.Contains(">40.00 USD<", html);
        Assert.Contains("Shipping fee:", html);
        Assert.Contains(">12.50 USD<", html);
        Assert.DoesNotContain("Shipping fee", Render(PrintDocs.BillA4, new OrderPrintModel(Order(), []))); // không có phí → ẩn dòng
    }

    [Fact]
    public void In_nhieu_loai_1_lan_xem_theo_tung_don_va_van_in_rieng_tung_loai()
    {
        var model = new OrderPrintModel(Order(), [new PrintItem("Dress", 2, "PCS", 20, null, "Vietnam")]);
        var html = OrderDocumentRenderer.RenderMany(PrintDocs.Parse("label-a6,bill-a4,invoice"), [model], Company, Now);

        // Khung xem theo từng đơn + 3 khung ẩn in riêng từng loại; nút như cũ
        Assert.Equal(4, html.Split("<iframe").Length - 1);
        Assert.Equal(3, html.Split("iframe class=\"off\"").Length - 1);
        Assert.Contains("In lần lượt tất cả", html);
        Assert.DoesNotContain("trừ shipping mark", html);
        Assert.True(html.IndexOf("In Vận đơn", StringComparison.Ordinal) < html.IndexOf("In Commercial invoice", StringComparison.Ordinal));
        Assert.True(html.IndexOf("In Commercial invoice", StringComparison.Ordinal) < html.IndexOf("In Shipping mark", StringComparison.Ordinal));
    }

    [Fact]
    public void Theo_tung_don_don_nao_xong_don_do_bill_mark_roi_invoice()
    {
        static OrderPrintModel M(long n)
        {
            var o = Order();
            o.OrderNumber = n;
            return new OrderPrintModel(o, [new PrintItem("Dress", 2, "PCS", 20, null, "Vietnam")]);
        }
        var orders = new[] { M(6900005), M(6900010), M(6900011) };

        // Vận đơn (đã kèm mark) + shipping mark + invoice: mark không in lần 2
        var html = OrderDocumentRenderer.ByOrder(PrintDocs.Parse("label-a6,invoice,bill-a4"), orders, Company, Now, marks: true);
        var heads = new[] { "Đơn 6900005", "Đơn 6900010", "Đơn 6900011" }.Select(h => html.IndexOf(h, StringComparison.Ordinal)).ToArray();
        Assert.All(heads, i => Assert.True(i >= 0));
        Assert.True(heads[0] < heads[1] && heads[1] < heads[2]);
        for (var k = 0; k < 3; k++)
        {
            var end = k < 2 ? heads[k + 1] : html.Length;
            var part = html[heads[k]..end];
            var bill = part.IndexOf("class=\"d-bill\"", StringComparison.Ordinal);
            var marks = part.IndexOf("class=\"bill-marks\"", StringComparison.Ordinal);
            var inv = part.IndexOf("class=\"d-inv\"", StringComparison.Ordinal);
            Assert.True(bill >= 0 && bill < marks && marks < inv);
            Assert.Equal(1, part.Split("class=\"bill-marks\"").Length - 1);
        }
        // Khổ giấy riêng từng phần, CSS mỗi mẫu gói trong khung
        Assert.Contains("@page inv { size: A4; margin: 10mm; }", html);
        Assert.Contains("div.d-bill.no-sender .bill-marks .sender-part", html);

        // Trừ shipping mark (máy in nhãn riêng): không còn mark
        Assert.DoesNotContain("class=\"bill-marks\"", OrderDocumentRenderer.ByOrder(PrintDocs.Parse("label-a6,invoice,bill-a4"), orders, Company, Now, marks: false));
        // Chỉ liên 2-3 + shipping mark: mark đứng sau bill
        var slips = OrderDocumentRenderer.ByOrder(PrintDocs.Parse("bill-a4-23-only,label-a6"), orders[..1], Company, Now, marks: true);
        Assert.True(slips.IndexOf("class=\"d-bill\"", StringComparison.Ordinal) < slips.IndexOf("class=\"bill-marks\"", StringComparison.Ordinal));
    }

    [Fact]
    public void In_1_loai_van_ra_trang_in_cu()
    {
        var html = OrderDocumentRenderer.RenderMany(PrintDocs.Parse("invoice"), [new OrderPrintModel(Order(), [])], Company, Now);

        Assert.DoesNotContain("<iframe", html);
        Assert.Contains("window.print()", html);
    }

    [Theory]
    [InlineData("bill-a4,invoice", true)]
    [InlineData(" invoice , invoice ", true)]
    [InlineData("bill-a4,abc", false)]
    [InlineData("", false)]
    public void Validator_nhan_nhieu_loai_ngan_dau_phay(string doc, bool valid)
    {
        var result = new VietAnExpress.Shipments.Printing.PrintOrdersQueryValidator().Validate(new PrintOrdersQuery(["1"], doc));
        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void CVCK_theo_mau_he_thong_cu()
    {
        var items = new[] { new PrintItem("Dried Mango", 2, "Bag", 5, null, "Vietnam", "Xoài sấy dẻo") };
        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Cvck, new OrderPrintModel(Order(), items)));

        Assert.Contains("CÔNG VĂN CAM KẾT NỘI DUNG HÀNG XUẤT", html);
        Assert.Contains("TP.HCM Ngày 29 tháng 9 năm 2026", html);
        Assert.Contains("Chi cục Hải Quan cửa khẩu Tân Sơn Nhất", html);
        Assert.Contains("Dried Mango / Xoài sấy dẻo", html);
        Assert.Contains("2.00 Bag", html);
        Assert.Contains("Grosweight</i>: 24.00", html);
        Assert.Contains("United Kingdom", html);
    }

    [Fact]
    public void Invoice_khong_co_chi_tiet_hang_thi_khong_tu_dien_dong()
    {
        // 11/11/2026: trước tự tạo 1 dòng từ tên hàng + giá trị tổng (Women dress, 2 × 20) — giờ để trống, ghi tay.
        Assert.Empty(new OrderPrintModel(Order(pieces: 2), []).InvoiceLines);
    }

    [Fact]
    public void Invoice_don_portal_in_du_dong_hang()
    {
        var items = new[] { new PrintItem("Dress", 2, "PCS", 20, "6204", "Vietnam"), new PrintItem("Scarf", 3, "PCS", 5, null, "Vietnam") };
        var html = Render(PrintDocs.Invoice, new OrderPrintModel(Order(), items));

        Assert.Contains("Scarf", html);
        Assert.Contains("6204", html);
        Assert.Contains("55.00", html); // 40 + 15
    }

    [Fact]
    public void Invoice_rieng_tung_kien_tach_hang_can_kich_thuoc_theo_kien()
    {
        var order = Order(pieces: 3);
        order.ShippingFee = 10;
        var items = new[]
        {
            new PrintItem("Dress", 2, "PCS", 20, null, "Vietnam", Package: 1),
            new PrintItem("Shirt", 1, "PCS", 15, null, "Vietnam", Package: 2),
            new PrintItem("Hat", 3, "PCS", 5, null, "Vietnam", Package: 3)
        };
        // 1 dòng kiện SL 2 (5 kg / kiện) + 1 dòng SL 1 (3 kg) → 3 kiện.
        var model = new OrderPrintModel(order, items, [new PrintPackage(2, 50, 40, 30, 5), new PrintPackage(1, 20, 20, 20, 3)]);

        var scopes = CommercialInvoice.InvoiceScope.PerPackage(model);

        Assert.True(model.InvoicePerPackage);
        Assert.Equal(3, scopes.Count);
        Assert.Equal(["Dress"], scopes[0].Lines.Select(l => l.Description));
        Assert.Equal(["Hat"], scopes[2].Lines.Select(l => l.Description));
        Assert.Equal([5m, 5m, 3m], scopes.Select(s => s.GrossKg));
        Assert.Equal(20m, scopes[2].Packages.Single().Length);
        Assert.Equal([10m, 0m, 0m], scopes.Select(s => s.ShippingFee)); // phí ship của đơn chỉ in ở invoice kiện 1

        var html = System.Net.WebUtility.HtmlDecode(Render(PrintDocs.Invoice, model));
        Assert.Equal(3 * CommercialInvoice.Copies, html.Split("class=\"page a4 invoice\"").Length - 1);
        Assert.Contains("1 (Package 2/3)", html);
    }

    [Fact]
    public void Invoice_chung_khi_khong_dong_nao_mang_so_kien()
    {
        var model = new OrderPrintModel(Order(), [new PrintItem("Dress", 2, "PCS", 20, null, "Vietnam")]);
        Assert.False(model.InvoicePerPackage);
        var html = Render(PrintDocs.Invoice, model);
        Assert.Equal(CommercialInvoice.Copies, html.Split("class=\"page a4 invoice\"").Length - 1);
    }

    [Theory]
    [InlineData("2", 2)]
    [InlineData(" 1 ", 1)]
    [InlineData("", null)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("1.5", null)]
    public void So_kien_cua_dong_hang(string value, int? expected) => Assert.Equal(expected, LegacyOrderFactory.PackageNumber(value));
}

public class OrderSheetTests
{
    [Fact]
    public void File_Excel_co_tieu_de_dong_du_lieu_va_dong_tong()
    {
        var orders = new List<LegacyOrder>
        {
            new() { Id = 1, OrderNumber = 6010839, BillConnect = "4681242285", ConsigneeName = "A", ConsigneeCountry = "NZ", Pieces = 1, WeightKg = 1.5m,
                Pod = "09/01/2026 08:46 Delivered", CreateDate = new DateTime(2026, 1, 5) },
            new() { Id = 2, OrderNumber = 90000001, ConsigneeName = "B", ConsigneeCountry = "UK", Pieces = 2, WeightKg = 24, CreateDate = new DateTime(2026, 9, 29) }
        };
        var labels = new Dictionary<string, string> { ["ok"] = "Đã phát", ["wait"] = "Chưa đi" };

        var bytes = OrderSheet.Build(orders, new DateTime(2026, 9, 29), "SCS CO., LTD", null, null, new DateTime(2026, 9, 29, 14, 0, 0), labels);

        using var book = new XLWorkbook(new MemoryStream(bytes));
        var ws = book.Worksheet(1);
        Assert.Equal("Bảng kê gửi hàng", ws.Cell(1, 1).GetString());
        Assert.Contains("SCS CO., LTD", ws.Cell(2, 1).GetString());
        Assert.Equal("Số vận đơn", ws.Cell(4, 2).GetString());
        Assert.Equal("6010839", ws.Cell(5, 2).GetString());
        Assert.Equal("Đã phát", ws.Cell(5, 19).GetString());
        Assert.Equal("Chưa đi", ws.Cell(6, 19).GetString());
        Assert.Equal("Tổng cộng", ws.Cell(7, 13).GetString());
        Assert.Equal("SUM(O5:O6)", ws.Cell(7, 15).FormulaA1);
    }
}
