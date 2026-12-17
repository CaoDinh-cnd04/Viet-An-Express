using VietAnExpress.Shipments.Pod;
using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>POD CS tải lên (09/12/2026): đọc chữ mẫu Detrack và thêm sự kiện "Delivered" vào hành trình.</summary>
public sealed class PodTests
{
    // Bố cục chữ PdfPig đọc ra từ POD Detrack (3PEX Singapore); số bill / người nhận / địa chỉ là dữ liệu giả.
    private const string Detrack = """
        SCHEDULED : 2026-12-08 STATUS : DELIVERED
        SERIAL NO. : N/A REASON : N/A
        CUSTOMER : Ms. TEST DETRACK NO. : DET0000000001
        GROUP : VIETAN HOLD TIME : N/A
        PIECES : 5 PHONE : 80000000
        TRACKING NO. : 1234567 ZONE : N/A
        DELIVER TO : INSTRUCTIONS :
        1 TEST ROAD , TEST BLOCK  # 01-01 TEST COMPLEX
        SINGAPORE  123456
        NO. SKU DESCRIPTION QTY REJECT REASON
        No line items
        DATE TIME : Tue, 08-Dec 2026, 04:26 PM LONGITUDE : 103.8
        PROOF OF DELIVERY
        SUBMITTED BY : JOHN at 2026-12-08 04:26 PM
        D.O. #: 1234567
        DELIVERY STATUS
        """;

    [Fact]
    public void Doc_POD_Detrack_ra_so_bill_gio_giao_nguoi_nhan_noi_giao()
    {
        var f = PodTextParser.Parse(Detrack);
        Assert.Equal("1234567", f.Bill);
        Assert.True(f.Delivered);
        Assert.Equal(new DateTime(2026, 12, 8, 16, 26, 0), f.DeliveredAt);
        Assert.Equal("JOHN", f.Receiver);
        Assert.Equal("Singapore", f.Location);
    }

    [Fact]
    public void Thieu_SUBMITTED_BY_thi_lay_gio_o_DATE_TIME_va_chu_la_thi_bo_trong()
    {
        var f = PodTextParser.Parse(Detrack.Replace("SUBMITTED BY : JOHN at 2026-12-08 04:26 PM", "", StringComparison.Ordinal));
        Assert.Equal(new DateTime(2026, 12, 8, 16, 26, 0), f.DeliveredAt);
        Assert.Null(f.Receiver);
        Assert.Equal(new PodFields(null, false, null, null, null), PodTextParser.Parse("ảnh scan không có chữ"));
    }

    [Fact]
    public void Trang_thai_that_bai_khong_phai_da_giao() =>
        Assert.False(PodTextParser.Parse("STATUS : FAILED DELIVERY\nTRACKING NO. : 1").Delivered);

    [Fact]
    public void Them_su_kien_POD_vao_hanh_trinh_va_danh_dau_da_giao()
    {
        var old = new HubEzEvent(new DateTime(2026, 12, 7, 9, 0, 0), "Arrived at facility", "Singapore", null);
        var track = new OrderTrack("1234567", new DateTime(2026, 12, 1), new HubEzTrack("1234567", [old], false), null, false);
        var pod = new PodEntry("1234567", new DateTime(2026, 12, 8, 16, 26, 0), "JOHN", "Singapore", 1, "cs", DateTime.Now);

        var result = PodOrderTracking.WithPod(track, pod);

        Assert.True(result.Delivered);
        Assert.True(result.Track!.Signed);
        Assert.Equal(["Delivered – received by JOHN", "Arrived at facility"], result.Track.Events.Select(e => e.Description));
        // Đã có sự kiện cùng phút cùng người nhận thì không thêm lần nữa.
        Assert.Equal(2, PodOrderTracking.WithPod(result, pod).Track!.Events.Count);
    }

    [Fact]
    public void Bill_chua_co_hanh_trinh_thi_POD_la_su_kien_duy_nhat()
    {
        var track = new OrderTrack("1234567", new DateTime(2026, 12, 1), null, null, false);
        var pod = new PodEntry("1234567", new DateTime(2026, 12, 8, 16, 26, 0), "JOHN", null, 1, "cs", DateTime.Now);
        Assert.Single(PodOrderTracking.WithPod(track, pod).Track!.Events);
    }

    [Theory]
    [InlineData("6199690", "6199690")]
    [InlineData(" 61 99690 ", "6199690")]
    [InlineData("../x", null)]
    [InlineData("", null)]
    public void So_bill_lam_ten_file_chi_chu_so(string bill, string? key) => Assert.Equal(key, PodLog.Key(bill));

    // Mẫu bảng CS gõ ở CMS (Order_TrackingDetail.Detail).
    private const string CmsDetail = """
        <table border="1" cellspacing="0" cellpadding="6">
            <tbody>
                <tr>
                    <td colspan="3" style="background-color:#d3d3d3;font-weight:bold;">2026-12-07</td>
                </tr>
                <tr>
                    <td>22:00:00</td>
                    <td>Arrived at Sort Facility</td>
                    <td>Singapore</td>
                </tr>
            </tbody>
        </table>
        """;

    private static readonly PodEntry Pod = new("1234567", new DateTime(2026, 12, 8, 16, 26, 0), "JOHN <A&B>", "Singapore", 1, "cs", DateTime.Now);

    [Fact]
    public void HTML_CMS_trong_thi_tao_bang_moi_dung_mau()
    {
        var html = PodTrackingDetail.Merge(null, Pod);
        Assert.Contains("2026-12-08</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>16:26:00</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Delivered – received by JOHN &lt;A&amp;B&gt;</td>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void HTML_CMS_co_san_thi_them_POD_len_dau_giu_nguyen_phan_CS_go_va_luu_lai_khong_lap()
    {
        var html = PodTrackingDetail.Merge(CmsDetail, Pod);
        Assert.True(html.IndexOf("2026-12-08", StringComparison.Ordinal) < html.IndexOf("2026-12-07", StringComparison.Ordinal));
        Assert.Contains("Arrived at Sort Facility", html, StringComparison.Ordinal);

        var again = PodTrackingDetail.Merge(html, Pod with { DeliveredAt = new DateTime(2026, 12, 8, 17, 0, 0) });
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(again, "Delivered – received by"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(again, "2026-12-08"));
        Assert.Contains("<td>17:00:00</td>", again, StringComparison.Ordinal);
    }

    [Fact]
    public void Cung_ngay_voi_dong_dau_thi_them_duoi_dong_ngay_do()
    {
        var html = PodTrackingDetail.Merge(CmsDetail, Pod with { DeliveredAt = new DateTime(2026, 12, 7, 23, 0, 0) });
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "2026-12-07"));
        Assert.True(html.IndexOf("23:00:00", StringComparison.Ordinal) < html.IndexOf("22:00:00", StringComparison.Ordinal));
    }

    [Fact]
    public void Xoa_POD_tra_lai_dung_phan_CS_go_bang_chi_co_POD_thi_rong()
    {
        var removed = PodTrackingDetail.Remove(PodTrackingDetail.Merge(CmsDetail, Pod));
        Assert.DoesNotContain("Delivered", removed, StringComparison.Ordinal);
        Assert.DoesNotContain("2026-12-08", removed, StringComparison.Ordinal);
        Assert.Contains("Arrived at Sort Facility", removed, StringComparison.Ordinal);
        Assert.Equal("", PodTrackingDetail.Remove(PodTrackingDetail.Merge(null, Pod)));
    }

    [Fact]
    public void Cot_POD_CMS_theo_mau_CS_go() =>
        Assert.Equal("08/12/2026 16:26, Delivered - Signed for by : JOHN <A&B>", PodTrackingDetail.Bod(Pod));
}
