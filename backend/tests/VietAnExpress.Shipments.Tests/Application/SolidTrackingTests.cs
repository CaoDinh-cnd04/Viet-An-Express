using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Tra Solid Logistics (Úc) cho bill đại lý SOLID — Orders.SupplierID 133 (08/12/2026).</summary>
public class SolidRulesTests
{
    private static readonly IReadOnlySet<int> Suppliers = new HashSet<int> { 133 };

    // Rút gọn từ kết quả thật của Solid cho 8976500073996 (bill 6198881): 2 kiện lặp cùng sự kiện.
    private const string Body = """
        {"success":true,"error":"","data":{"consignment_no":"8976500073996","events":{
          "00093275104384449357":[
            {"status":"Air Cargo Sent","description":"EDI_SEND","date":"2026-12-03 14:17:44"},
            {"status":"Air Cargo Clear","description":"CLEAR","date":"2026-12-03 19:10:50"}],
          "00093275104384449364":[
            {"status":"Air Cargo Sent","description":"EDI_SEND","date":"2026-12-03 14:17:44"},
            {"status":"Air Cargo Clear","description":"CLEAR","date":"2026-12-03 19:10:50"}],
          "8976500073996":[
            {"status":"LMD Transaction","description":"SHIPPING INFORMATION RECEIVED BY AUSTRALIA POST","date":"2026-12-03 15:13:05"}]}}}
        """;

    private static OrderTrack Order(string? awb, int? supplier = 133, bool delivered = false) =>
        new("6198881", new DateTime(2026, 12, 3), null, null, delivered, ConnectAwb: awb, SupplierId: supplier);

    [Theory]
    [InlineData("8976500073996", 133, "8976500073996")]
    [InlineData(" 36cb6313319501000935100 ", 133, "36CB6313319501000935100")]
    [InlineData("8976500073996", 1154, null)] // đại lý khác
    [InlineData("", 133, null)]
    [InlineData(null, 133, null)]
    public void Chi_hoi_Solid_voi_bill_dai_ly_Solid(string? awb, int supplier, string? expected) =>
        Assert.Equal(expected, SolidRules.Code(Order(awb, supplier), Suppliers));

    [Fact]
    public void Da_giao_thi_khong_hoi_lai() =>
        Assert.Null(SolidRules.Code(Order("8976500073996", delivered: true), Suppliers));

    [Fact]
    public void Doc_hanh_trinh_gop_kien_bo_trung()
    {
        var track = SolidRules.Parse("8976500073996", Body)!;
        Assert.False(track.Signed);
        Assert.Equal(["Air Cargo Clear", "SHIPPING INFORMATION RECEIVED BY AUSTRALIA POST", "Air Cargo Sent"],
            track.Events.Select(e => e.Description));
        Assert.Equal(new DateTime(2026, 12, 3, 19, 10, 50), track.Events[0].Time);
    }

    [Fact]
    public void Su_kien_Delivered_la_da_giao()
    {
        var track = SolidRules.Parse("X", """{"success":true,"data":{"events":{"X":[{"status":"LMD Transaction","description":"Delivered - Left in a safe place","date":"2026-12-05 10:00:00"}]}}}""")!;
        Assert.True(track.Signed);
    }

    [Fact]
    public void Ma_khong_co_hoac_loi_thi_null()
    {
        Assert.Null(SolidRules.Parse("6198881", """{"success":false,"error":"Consignment No Not Found In System","data":[]}"""));
        Assert.Null(SolidRules.Parse("6198881", "404 page not found"));
        Assert.Null(SolidRules.Parse("6198881", """{"success":true,"data":{"events":{}}}"""));
    }

    [Fact]
    public void Ghep_vao_hanh_trinh_cu() =>
        Assert.Equal(3, DhlRules.Apply(Order("8976500073996"), SolidRules.Parse("8976500073996", Body)!).Track!.Events.Count);
}
