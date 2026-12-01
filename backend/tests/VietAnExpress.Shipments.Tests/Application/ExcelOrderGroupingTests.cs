using VietAnExpress.Shipments.Import;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Mẫu gọn 20/11/2026: dòng cùng STT (hoặc trống STT và trống người nhận) gộp vào đơn phía trên.</summary>
public class ExcelOrderGroupingTests
{
    private static SheetRow Row(int line, params (string Key, string Value)[] cells) =>
        new(line, cells.ToDictionary(c => c.Key, c => c.Value));

    [Fact]
    public void Dong_cung_STT_gop_kien_va_mat_hang_danh_so_tiep()
    {
        var rows = ExcelOrderGrouping.Group([
            Row(3, ("stt", "1"), ("cnee_company", "ABC"), ("qty_pack_1", "2"), ("gw_1", "10"), ("product_en_1", "DRESS"), ("qty_1", "10")),
            Row(4, ("stt", "1"), ("qty_pack_1", "1"), ("gw_1", "1.5"), ("product_en_1", "SCARF"), ("qty_1", "5")),
            Row(5, ("stt", "2"), ("cnee_company", "XYZ"), ("qty_pack_1", "1"), ("gw_1", "0.5"))
        ]);

        Assert.Equal(2, rows.Count);
        Assert.Equal(3, rows[0].Line);
        Assert.Equal(("1", "1.5", "SCARF", "5"), (rows[0]["qty_pack_2"], rows[0]["gw_2"], rows[0]["product_en_2"], rows[0]["qty_2"]));
        Assert.Equal("XYZ", rows[1]["cnee_company"]);
    }

    [Fact]
    public void Trong_STT_va_trong_nguoi_nhan_la_dong_tiep_cua_don_tren()
    {
        var rows = ExcelOrderGrouping.Group([
            Row(3, ("cnee_company", "ABC"), ("qty_pack_1", "1"), ("gw_1", "2")),
            Row(4, ("qty_pack_1", "3"), ("gw_1", "6")),
            Row(5, ("cnee_company", "XYZ"), ("qty_pack_1", "1"), ("gw_1", "1"))
        ]);

        Assert.Equal(2, rows.Count);
        Assert.Equal("3", rows[0]["qty_pack_2"]);
    }

    [Fact]
    public void Mau_cu_moi_dong_1_don_giu_nguyen_nhom_cot_danh_so()
    {
        var rows = ExcelOrderGrouping.Group([
            Row(3, ("cnee_company", "ABC"), ("qty_pack_1", "1"), ("qty_pack_2", "2"), ("product_en_1", "A"), ("product_en_3", "C")),
            Row(4, ("cnee_company", "XYZ"), ("qty_pack_1", "1"))
        ]);

        Assert.Equal(2, rows.Count);
        Assert.Equal(("2", "C"), (rows[0]["qty_pack_2"], rows[0]["product_en_3"]));
    }

    [Fact]
    public void Ten_cot_khong_so_cua_mau_gon_la_nhom_1()
    {
        Assert.Equal("qty_pack_1", ExcelOrderGrouping.OrderHeader(ExcelSheetReader.NormalizeHeader("Qty_Pack")));
        Assert.Equal("l_1", ExcelOrderGrouping.OrderHeader(ExcelSheetReader.NormalizeHeader(" L ")));
        Assert.Equal("unit_price_1", ExcelOrderGrouping.OrderHeader(ExcelSheetReader.NormalizeHeader("Unit_Price")));
        Assert.Equal("hs_code_1", ExcelSheetReader.NormalizeHeader("HS_Code"));
        Assert.Equal("product_en", ExcelSheetReader.NormalizeHeader("Product_en")); // file nhập invoice đọc chung, giữ nguyên
        Assert.Equal("qty_pack_2", ExcelSheetReader.NormalizeHeader("Qty_Pack_2"));
        Assert.Equal("cnee_city", ExcelSheetReader.NormalizeHeader("Cnee_City"));
    }
}
