using System.Net;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Mục người gửi của bill A4: đơn hệ thống cũ in đúng thứ tự cột như bill cũ, đơn portal theo thứ tự mới.</summary>
public class BillSenderLinesTests
{
    private static LegacyOrder Order(string? email, string? address) => new()
    {
        SenderName = "=====(VA Bình Dương)", SenderAddress = address, SenderContactName = "LÊ THỊ MỘNG THÚY",
        SenderPhone = "0395673926", SenderEmail = email, SenderPostalCode = "700000"
    };

    /// <summary>Vị trí từng đoạn chữ trong HTML (đã HtmlEncode như trang in) — phải có đủ và đúng thứ tự.</summary>
    private static void InOrder(string html, params string[] parts)
    {
        var at = parts.Select(p => html.IndexOf(p.StartsWith('>') ? p : WebUtility.HtmlEncode(p), StringComparison.Ordinal)).ToList();
        Assert.All(at, i => Assert.True(i >= 0));
        Assert.Equal(at.OrderBy(i => i), at);
    }

    [Theory]
    [InlineData("178 CMT8, khu phố An Thạnh, TP HCM", true)]
    [InlineData("shop@example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Cot_email_khong_phai_email_la_don_he_thong_cu(string? email, bool legacy) =>
        Assert.Equal(legacy, BillA4.LegacySenderLayout(Order(email, "=")));

    [Fact]
    public void Don_cu_in_dung_thu_tu_cot_nhu_bill_cu()
    {
        var html = BillA4.SenderLines(new OrderPrintModel(Order("178 CMT8, khu phố An Thạnh, TP HCM", "="), []));
        InOrder(html, "=====(VA Bình Dương)", ">=<", "Postal code:", "LÊ THỊ MỘNG THÚY", "0395673926", "178 CMT8, khu phố An Thạnh, TP HCM");
        Assert.Contains("class=\"ln wrap\"", html); // địa chỉ ở cột Email được xuống 2 dòng
    }

    [Fact]
    public void Don_portal_cung_thu_tu_nhu_bill_cu()
    {
        // 11/11/2026: tên · địa chỉ (1 dòng) · nước + postal code · người liên hệ · SĐT · email — như hệ thống cũ.
        var html = BillA4.SenderLines(new OrderPrintModel(Order("shop@example.com", "241 Tân Xuân\nBắc Từ Liêm"), []));
        InOrder(html, "=====(VA Bình Dương)", "241 Tân Xuân, Bắc Từ Liêm", "Postal code:", "LÊ THỊ MỘNG THÚY", "0395673926", "shop@example.com");

        // Không có email: vẫn đủ 6 dòng, dòng cuối để trống.
        var empty = BillA4.SenderLines(new OrderPrintModel(Order(null, "241 Tân Xuân"), []));
        Assert.EndsWith("<div class=\"ln wrap\"></div>", empty);
        Assert.Equal(6, System.Text.RegularExpressions.Regex.Matches(empty, "<div class=\"ln").Count);
    }

    [Fact]
    public void Shipper_fwd_in_dong_cuoi_khi_co()
    {
        var o = Order("shop@example.com", "241 Tân Xuân");
        o.ForwarderShipperName = "CÔNG TY MAY ABC";
        var html = BillA4.SenderLines(new OrderPrintModel(o, []));
        InOrder(html, "shop@example.com", "Shipper FWD:", "CÔNG TY MAY ABC");
        Assert.Equal(7, System.Text.RegularExpressions.Regex.Matches(html, "<div class=\"ln").Count);
    }
}
