using VietAnExpress.Identity.Shared;
using Xunit;

namespace VietAnExpress.Identity.Tests;

public class OtpEmailTests
{
    private static readonly EmailCompany Company = new("Việt An Express", "14 Sâm Sơn", "+84 909 805 845", "www.vietanexpress.com.vn", "https://portal.test");

    [Fact]
    public void Email_otp_tieu_de_khong_co_ma_ma_noi_bat_trong_noi_dung_va_ban_chu_thuan()
    {
        var m = OtpEmail.Build("khach@congty.vn", "Nguyễn An", "482913", TimeSpan.FromMinutes(5), "Đổi mật khẩu ngay.", Company);

        // 15/12/2026: máy chủ email giữ lại thư có mã trong tiêu đề
        Assert.Equal("Mã đăng nhập portal Việt An", m.Subject);
        Assert.Equal(["khach@congty.vn"], m.To);
        Assert.Null(m.Attachments);
        Assert.Contains("482913", m.HtmlBody);
        Assert.Contains("5 phút", m.HtmlBody);
        Assert.Contains("Nguyễn An", m.HtmlBody);
        Assert.Contains("Không chia sẻ mã này", m.HtmlBody);
        Assert.Contains("Đổi mật khẩu ngay.", m.HtmlBody);
        Assert.Contains("909 805 845", m.HtmlBody);
        Assert.DoesNotContain("display:none", m.HtmlBody);
        Assert.Contains("\n        482913\n", m.Body);
        Assert.Contains("Đổi mật khẩu ngay.", m.Body);
    }

    [Fact]
    public void Ten_nguoi_nhan_duoc_ma_hoa_html()
    {
        var html = OtpEmail.Html("<b>x</b>", "111111", "5", "Ghi chú", Company);
        Assert.DoesNotContain("<b>x</b>", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
    }
}
