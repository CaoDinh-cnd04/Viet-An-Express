using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Ref no. (CustomerBill) in ở thanh người gửi cả 3 liên bill A4; trống thì không in; dài thì thu chữ / xuống dòng, không cắt (13/11/2026).</summary>
public class BillRefNoTests
{
    [Fact]
    public void Co_ref_no_thi_in_kem_nhan() =>
        Assert.Equal("<span class=\"ref-no ref-12\"><i>Ref no.:</i> 1254232</span>", BillA4.RefNo(new LegacyOrder { CustomerBill = " 1254232 " }));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Khong_co_ref_no_thi_khong_in(string? refNo) =>
        Assert.Equal("", BillA4.RefNo(new LegacyOrder { CustomerBill = refNo }));

    [Fact]
    public void Ref_no_duoc_ma_hoa_html() =>
        Assert.Contains("A&amp;B&lt;1&gt;", BillA4.RefNo(new LegacyOrder { CustomerBill = "A&B<1>" }));

    // Cỡ chữ đo bằng ảnh in thử (Edge, 13/11/2026): chữ hoa rộng hơn chữ số nên cùng số ký tự vẫn khác cỡ.
    [Theory]
    [InlineData("1254232", "ref-12")]
    [InlineData("155704467361-ABCDEFG", "ref-12")]
    [InlineData("PO-2026-11-13-SHOP-ABC-1234567890", "ref-11")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ12", "ref-10")]
    [InlineData("12345678901234567890123456789012345678901234567890", "ref-8")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ-ABCDEFGHIJKLMNOPQRSTUVW", "ref-wrap")]
    [InlineData("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW", "ref-wrap")]
    public void Ref_no_dai_thu_nho_chu_roi_moi_xuong_dong(string refNo, string css) =>
        Assert.Equal(css, BillA4.RefNoClass(refNo));

    [Fact]
    public void Thanh_nguoi_gui_goi_tieu_de_mot_khoi_de_dau_hai_cham_khong_troi()
    {
        var html = BillA4.Render(new OrderPrintModel(new LegacyOrder { OrderNumber = 6183757, CustomerBill = "1254232" }, []),
            new CompanyInfo(), new DateTime(2026, 11, 13), shipperCopy: true, marks: false);
        Assert.Equal(3, html.Split("<span class=\"bar-title\">1. Thông tin người gửi <i>(Sender's information)</i>:</span><span class=\"ref-no").Length - 1);
    }

    [Fact]
    public void Kien_khong_nhap_can_kich_thuoc_van_in_o_can_de_trong()
    {
        // 13/11/2026: kiện bỏ trống dài / rộng / cao / cân vẫn in bill; ô TL thực / TL quy đổi để trống, không in "0.0".
        var m = new OrderPrintModel(new LegacyOrder { OrderNumber = 6183757, Pieces = 1 }, [], [new PrintPackage(1, 0, 0, 0, 0)]);
        var html = BillA4.Render(m, new CompanyInfo(), new DateTime(2026, 11, 13), shipperCopy: false, marks: false);
        Assert.Contains("<div class=\"pv w\"></div>", html);
        Assert.DoesNotContain("<div class=\"pv w\">0.0</div>", html);
        Assert.DoesNotContain("*(0*0*0)", html);
        Assert.Equal("", BillA4.KgOrBlank(0));
        Assert.Equal("2.5", BillA4.KgOrBlank(2.5m));
    }
}

/// <summary>Dòng dịch vụ dưới số bill A4 thu chữ cho vừa 1 dòng (18/11/2026 — "Chuyên tuyến - Sin (Đông lạnh)" bị che dòng 2).</summary>
public class BillRouteTests
{
    [Theory]
    [InlineData("CT-Sin(Đ.Lạnh)", "route-14")]
    [InlineData("CT Sin (Tiet Kiem)", "route-14")]
    [InlineData("DHL-SIN", "route-14")]
    public void Ma_in_ngan_giu_14px(string text, string css) => Assert.Equal(css, BillA4.RouteClass(text));

    [Theory]
    [InlineData("Chuyên tuyến - Sin (Đông lạnh)")]
    [InlineData("Chuyên tuyến - Singapore (Tiết Kiệm)")]
    [InlineData("Chuyên tuyến - AU_Toll Vip (Hàng thường)")]
    public void Ten_dai_thu_nho_khong_xuong_dong(string text)
    {
        var css = BillA4.RouteClass(text);
        Assert.StartsWith("route-", css);
        Assert.NotEqual("route-14", css);
    }

    [Fact]
    public void Qua_dai_thi_8px_xuong_dong()
    {
        Assert.Equal("route-wrap", BillA4.RouteClass(new string('W', 40)));
    }
}
