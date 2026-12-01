using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Tra SPX Express Singapore cho bill LINEX SIN mã "SPXSG…" (25/11/2026 — tạm nối).</summary>
public class SpxRulesTests
{
    // Rút gọn từ kết quả thật của spx.sg cho SPXSG06127043612B (bill 6191178).
    private const string Body = """
        {"retcode":0,"data":{"order_info":{"spx_tn":"SPXSG06127043612B","tracking_code_group_name":"Delivered"},
          "sls_tracking_info":{"sls_tn":"SG263577","records":[
            {"tracking_code":"F980","description":"Parcel has been delivered","actual_time":1795053803,"milestone_code":8,"current_location":{"location_name":""}},
            {"tracking_code":"F510","description":"[Singapore] Parcel has arrived at sorting facility","actual_time":1795053782,"milestone_code":5,
             "current_location":{"location_name":"Pandan Sorting Center"}}
          ]}}}
        """;

    private static OrderTrack Order(string? awb, bool delivered = false) =>
        new("6191178", new DateTime(2026, 11, 13), null, null, delivered, ConnectAwb: awb, SupplierId: 30);

    [Theory]
    [InlineData("SPXSG06127043612B", "SPXSG06127043612B")]
    [InlineData("SPXSG06917961359B[]", "SPXSG06917961359B")] // CS gõ kèm ký tự thừa
    [InlineData(" spxsg06127043612b ", "SPXSG06127043612B")]
    [InlineData("1ZXX77160496328007", null)]
    [InlineData("LP903558787SG", null)]
    [InlineData(null, null)]
    public void Chi_hoi_SPX_voi_ma_SPXSG(string? awb, string? expected) =>
        Assert.Equal(expected, SpxRules.Code(Order(awb)));

    [Fact]
    public void Da_giao_thi_khong_hoi_lai() =>
        Assert.Null(SpxRules.Code(Order("SPXSG06127043612B", delivered: true)));

    [Fact]
    public void Doc_hanh_trinh_gio_Singapore_va_da_giao()
    {
        var track = SpxRules.Parse("SPXSG06127043612B", Body)!;
        Assert.True(track.Signed);
        Assert.Equal(2, track.Events.Count);
        Assert.Equal("Parcel has been delivered", track.Events[0].Description);
        Assert.Null(track.Events[0].Location);
        Assert.Equal("Pandan Sorting Center", track.Events[1].Location);
        // 1795053782 = 2026-11-19 02:03:02 UTC → 10:03:02 giờ Singapore
        Assert.Equal(new DateTime(2026, 11, 19, 10, 3, 2), track.Events[1].Time);
    }

    [Fact]
    public void Ma_khong_co_hoac_loi_thi_null()
    {
        Assert.Null(SpxRules.Parse("SPXSG00000000000B", """{"retcode":2,"message":"get logistic order index map error"}"""));
        Assert.Null(SpxRules.Parse("SPXSG00000000000B", "<html>"));
        Assert.Null(SpxRules.Parse("SPXSG00000000000B", """{"retcode":0,"data":{}}"""));
    }

    [Fact]
    public void Ghep_vao_hanh_trinh_cu_va_bao_da_giao()
    {
        var merged = DhlRules.Apply(Order("SPXSG06127043612B"), SpxRules.Parse("SPXSG06127043612B", Body)!);
        Assert.True(merged.Delivered);
        Assert.Equal(2, merged.Track!.Events.Count);
    }
}
