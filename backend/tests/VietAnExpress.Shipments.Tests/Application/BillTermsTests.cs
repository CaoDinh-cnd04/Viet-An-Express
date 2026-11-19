using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Điều khoản cạnh liên 1 bill A4: bản rút ý ĐKDV-2026.09 (13/11/2026), QR + link tới trang /dieu-khoan theo PortalUrl.</summary>
public class BillTermsTests
{
    [Fact]
    public void Dieu_khoan_moi_tieu_de_khong_ghi_ban_rut_gon_va_link_theo_portal()
    {
        var c = new CompanyInfo { PortalUrl = "http://vietanexpress.com.vn/" };
        var html = BillA4.Terms(c);
        Assert.Contains("<div class=\"t-title\">ĐIỀU KHOẢN DỊCH VỤ</div>", html);
        Assert.DoesNotContain("ĐIỀU KHOẢN DỊCH VỤ (bản rút gọn)", html);
        Assert.Contains("6. Khiếu nại và lưu ý khác", html);
        Assert.Contains("http://vietanexpress.com.vn/dieu-khoan", html);
        Assert.Contains("<svg", html); // QR bản đầy đủ
        Assert.Equal("http://vietanexpress.com.vn/dieu-khoan", BillA4.TermsUrl(c));
    }

    [Fact]
    public void Chi_lien_1_co_dieu_khoan()
    {
        var m = new OrderPrintModel(new LegacyOrder { OrderNumber = 6183757 }, []);
        Assert.Contains("terms-col", BillA4.Render(m, new CompanyInfo(), new DateTime(2026, 11, 13)));
        Assert.DoesNotContain("terms-col", BillA4.Render(m, new CompanyInfo(), new DateTime(2026, 11, 13), shipperCopy: false));
    }
}
