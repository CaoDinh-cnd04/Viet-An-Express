using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class ShippingWeightTests
{
    private static OrderPayload.PackagePart Package(string weight, string length = "20", string width = "30", string height = "40", string qty = "1") =>
        new() { Qty = qty, Weight = weight, Length = length, Width = width, Height = height };

    [Theory]
    [InlineData("")]
    [InlineData("DHL")]
    [InlineData("Fedex")]
    [InlineData("UPS")]
    [InlineData("Aramex")]
    [InlineData("SEA")]
    [InlineData("Chuyên tuyến")]
    public void Lay_max_tung_kien_roi_cong_giu_he_so_5000(string carrier)
    {
        Assert.Equal(5000m, ShippingRules.VolumetricDivisor);
        var p = new OrderPayload { Service = new() { Carrier = carrier }, Packages = [Package("6"), Package("2", "30", "50", "10")] };
        var order = LegacyOrderFactory.FromPayload(p, new(1, "Test", null, null, null), 100, new DateTime(2026, 10, 13));
        Assert.Equal(8m, order.WeightKg); // MaVanDon.Trong_Luong = cân thực tổng như hệ thống cũ (6 + 2); cân tính cước ở dòng kiện
        var lines = LegacyOrderFactory.PackageLines(p, 100);
        Assert.Equal(8m, lines.Sum(x => x.WeightKg));
        Assert.Equal(8m, lines.Sum(x => x.VolumetricKg)); // 4,8 → 5 và 3 — quy đổi mỗi dòng làm tròn lên 0,5 kg
        Assert.Equal(9m, lines.Sum(x => x.ChargeableKg));
    }

    [Theory]
    [InlineData("UPS - VN Saver", "1.1", "3", 4.5)]
    [InlineData("UPS|VN Expedited", "1.1", "3", 6)]
    [InlineData("DHL - VN", "1.1", "3", 4.5)]
    [InlineData("Fedex - VN", "1.1", "3", 4.5)]
    [InlineData("Chuyên tuyến - Singapore", "1.1", "3", 4.5)] // 1,1 → 1,5 × 3
    [InlineData("UPS - VN Saver", "1.5001", "1", 2)]
    [InlineData("UPS - VN Saver", "1.5", "1", 1.5)]
    public void Lam_tron_dung_tung_kien_hay_tong_lo(string service, string weight, string qty, double expected) =>
        Assert.Equal((decimal)expected, LegacyOrderFactory.ChargeableWeight([Package(weight, "", "", "", qty)], 0, service));

    [Theory]
    [InlineData("0.21", 0.25)]
    [InlineData("0.66", 0.7)]
    [InlineData("0.25", 0.25)]
    [InlineData("0.03", 0.05)]
    [InlineData("0.8445", 0.85)]
    [InlineData("0.96", 1)]
    [InlineData("1", 1)]
    [InlineData("1.11", 1.2)]
    [InlineData("1.56", 1.6)]
    [InlineData("2.04", 2.1)]
    public void Ecommerce_duoi_1kg_bac_0_05_tu_1kg_bac_0_1(string weight, double expected) =>
        Assert.Equal((decimal)expected, LegacyOrderFactory.ChargeableWeight([Package(weight, "", "", "")], 0, "Ecommerce|SING POST"));

    [Fact]
    public void Ecommerce_lam_tron_tung_kien_ca_quy_doi()
    {
        // 19 × 10 × 9 / 5000 = 0,342 → 0,35 (bậc 0,05 — 12/11/2026); 0,21 × 2 kiện → 0,25 × 2 = 0,5.
        Assert.Equal(0.35m, LegacyOrderFactory.ChargeableWeight([Package("0.25", "19", "10", "9")], 0, "Ecommerce|SING POST"));
        Assert.Equal(0.5m, LegacyOrderFactory.ChargeableWeight([Package("0.21", "", "", "", "2")], 0, "Ecommerce|SING POST"));
        var p = new OrderPayload { Service = new() { Carrier = "Ecommerce", Hub = "Việt An" }, Packages = [Package("0.25", "19", "10", "9")] };
        var line = Assert.Single(LegacyOrderFactory.PackageLines(p, 100));
        Assert.Equal((0.35m, 0.35m), (line.VolumetricKg, line.ChargeableKg));
    }

    [Fact]
    public void Dong_nhieu_kien_luu_dung_so_tung_kien_nhan_lai_khong_lech()
    {
        var p = new OrderPayload { Service = new() { Carrier = "Chuyên tuyến" }, Packages = [Package("1", "30", "20", "10", "3")] };
        var line = Assert.Single(LegacyOrderFactory.PackageLines(p, 100));
        Assert.Equal((1.5m, 1.5m), (line.VolumetricKg, line.ChargeableKg));
        Assert.Equal((4.5m, 4.5m), (line.LineVolumetricKg, line.LineChargeableKg));
    }

    [Theory]
    [InlineData("DHL", 30, 30)]
    [InlineData("DHL", 30.1, 31)]
    [InlineData("DHL", 31.5, 32)]
    [InlineData("Fedex - VN", 20.1, 20.5)]
    [InlineData("Fedex - VN", 20.51, 21)]
    [InlineData("Fedex - SIN 3 (FICP)", 31.1, 31.5)]
    [InlineData("Fedex - SIN 3 (FICP)", 32.51, 33)]
    public void Lam_tron_tong_dung_nguong(string service, double total, double expected) =>
        Assert.Equal((decimal)expected, ShippingRules.ShipmentWeight((decimal)total, ShippingRules.Rule(service)));

    [Fact]
    public void Kich_thuoc_lam_tron_dung_hang_va_so_quy_doi_da_luu_duoc_giu_khi_xem_in()
    {
        Assert.Equal(20.5m * 20.5m * 21 / 5000, ShippingRules.Volume(20.1m, 20.5m, 20.9m, ShippingRules.Rule("UPS")));
        Assert.Equal(20.5m * 20.5m * 21 / 5000, ShippingRules.Volume(20.1m, 20.5m, 20.9m, ShippingRules.Rule("Fedex")));
        Assert.Equal(30.5m, ShippingRules.Dimension(30.2m, ShippingRules.Rule("Chuyên tuyến")));
        Assert.Equal(30.2m, ShippingRules.Dimension(30.2m, ShippingRules.Rule("Ecommerce")));
        var stored = new LegacyPackageLine { Quantity = 2, LengthCm = 21, WidthCm = 21, HeightCm = 21, WeightKg = 1, VolumetricKg = 1.725m, ChargeableKg = 2 }; // số 1 kiện
        Assert.Equal(3.45m, LegacyOrderView.ToPackageDto(stored).VolumetricWeight); // cả dòng = 1 kiện × SoLuong
        Assert.Equal(4m, LegacyOrderView.ToPackageDto(stored).ChargeableWeight);
        var print = LegacyOrderLinesReader.ToPrint(stored);
        Assert.Equal(3.45m, print.VolumeKg);
        Assert.All(BillA4.PieceList([print], 2), piece => Assert.Equal(1.725m, piece!.VolumeKg));
    }
}
