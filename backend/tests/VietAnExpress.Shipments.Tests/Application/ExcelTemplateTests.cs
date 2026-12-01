using ClosedXML.Excel;
using VietAnExpress.Shipments.Import;
using VietAnExpress.Shipments.OrderData;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>File mẫu web/public/templates/Mau_Excel_Tao_Don.xlsx (mẫu gọn 20/11/2026, 27 cột) phải khớp bộ đọc ExcelOrderParser.</summary>
public class ExcelTemplateTests
{
    private static string TemplatePath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "web", "public", "templates", "Mau_Excel_Tao_Don.xlsx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "web", "public", "templates", "Mau_Excel_Tao_Don.xlsx");
    }

    /// <summary>Cột parser đọc (cột lặp kiện / sản phẩm theo số thứ tự).</summary>
    private static bool Known(string h) =>
        h is "stt" or "ref_no" or "service" or "hub" or "shipper_att" or "shipper_tel" or "shipper_email" or "shipper_tax" or "shipper_address"
            or "cnee_country_code" or "cnee_company" or "cnee_contact_name" or "cnee_tel" or "cnee_email" or "cnee_taxid" or "cnee_ioss"
            or "cnee_eori" or "cnee_postalcode" or "cnee_city" or "cnee_state" or "add1" or "add2" or "add3" or "type" or "description"
            or "currency" or "export_type" or "invoice_value" or "shipping_fee"
        || new[] { "qty_pack_", "pack_type_", "l_", "w_", "h_", "gw_", "product_en_", "product_vn_", "manufacturer_", "org_country_",
            "hs_code_", "qty_", "unit_", "unit_price_" }.Any(p => h.StartsWith(p, StringComparison.Ordinal) && int.TryParse(h[p.Length..], out _));

    [Fact]
    public void Sheet_DATA_du_cot_bat_buoc_moi_cot_deu_doc_duoc_khong_co_dong_du_lieu()
    {
        using var stream = File.OpenRead(TemplatePath());
        var sheet = ExcelOrderGrouping.WithNumberedColumns(ExcelSheetReader.Read(stream));
        Assert.Empty(ExcelOrderParser.MissingHeaders(sheet.Headers));
        Assert.DoesNotContain(sheet.Headers, h => !Known(h));
        Assert.Empty(sheet.Rows); // dòng 2 giải thích bị bỏ qua, mẫu không kèm dữ liệu
    }

    [Fact]
    public void Sheet_VI_DU_import_hop_le()
    {
        // Đổi sheet VÍ DỤ thành DATA rồi đọc như file khách tải lên.
        using var book = new XLWorkbook(TemplatePath());
        book.Worksheet("DATA").Delete();
        book.Worksheet("VÍ DỤ").Name = "DATA";
        using var ms = new MemoryStream();
        book.SaveAs(ms);
        ms.Position = 0;
        var sheet = ExcelOrderGrouping.WithNumberedColumns(ExcelSheetReader.Read(ms));
        var ctx = new ImportContext(new LegacyCustomerRef(42, "SCS CO., LTD", "MR A", "0909000000", "a@scs.vn", Address: "14 Sam Sơn, TP.HCM"),
            "DHL", "Singapore", "TP.HCM", new Dictionary<string, ImportCountry>(StringComparer.OrdinalIgnoreCase)
            {
                ["US"] = new("US", "United States", "+1"), ["SG"] = new("SG", "Singapore", "+65"), ["VN"] = new("VN", "Vietnam", "+84")
            });
        // Mẫu gọn (20/11/2026): đơn 1 ghi 2 dòng cùng STT (2 nhóm kiện, 2 mặt hàng) → 3 dòng dữ liệu = 2 đơn.
        Assert.Equal(3, sheet.Rows.Count);
        var rows = ExcelOrderGrouping.Group(sheet.Rows).Select(r => ExcelOrderParser.Parse(r, ctx)).ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.True(r.IsValid, string.Join("; ", r.Errors)));
        Assert.Equal(("PACK", 3, 2), (rows[0].Payload.Shipment.Type, int.Parse(rows[0].Payload.Shipment.Pieces), rows[0].Payload.Invoice.Items.Count));
        Assert.Equal(11.5m, rows[0].GrossKg);
        Assert.Equal("9258875000", rows[0].Payload.Receiver.Tel);
        // Cột bỏ khỏi mẫu gọn lấy mặc định.
        Assert.Equal(("USD", "GIFT", "CARTON"), (rows[0].Payload.Invoice.Currency, rows[0].Payload.Invoice.ExportType, rows[0].Payload.Packages[1].Type));
        Assert.Equal("DOC", rows[1].Payload.Shipment.Type);
    }

    [Fact]
    public void Mau_gon_chi_khoang_30_cot()
    {
        using var stream = File.OpenRead(TemplatePath());
        Assert.InRange(ExcelOrderGrouping.WithNumberedColumns(ExcelSheetReader.Read(stream)).Headers.Count, 20, 30);
    }
}
