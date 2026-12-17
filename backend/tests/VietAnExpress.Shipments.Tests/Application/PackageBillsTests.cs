using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class PackageBillsTests
{
    private static LegacyPackageLine Package(int qty, decimal kg) => new() { Quantity = qty, PackType = "CARTON", WeightKg = kg, ChargeableKg = kg + 1 };
    private static LegacyInvoiceLine Item(int? package, decimal amount) => new() { DescriptionEn = $"P{package}", Amount = amount, Package = package };

    [Theory]
    [InlineData("Chuyên tuyến|AU_AuPost", true)]
    [InlineData("Chuyên tuyến|EU", true)]
    [InlineData("Chuyên tuyến|Canada", true)]
    [InlineData("Chuyên tuyến|UK", true)]
    [InlineData("Chuyên tuyến|AU_Toll Vip (Hàng thường)", false)]
    [InlineData("DHL|UK", false)]
    [InlineData(null, false)]
    public void Chi_cac_tuyen_moi_kien_1_bill(string? service, bool expected) => Assert.Equal(expected, PackageBills.Applies(service));

    [Fact]
    public void Tach_3_kien_thanh_3_bill_kem_hang_can_gia_tri_cua_kien()
    {
        LegacyPackageLine[] packages = [Package(2, 3), Package(1, 5)];
        LegacyInvoiceLine[] items = [Item(1, 10), Item(3, 30), Item(2, 20), Item(3, 5)];
        Assert.Null(PackageBills.Problem(packages, items));

        var bills = PackageBills.Split(packages, items);
        var orders = bills.Select((b, i) =>
        {
            var o = new LegacyOrder { Pieces = 3, WeightKg = 11, GoodsValue = 65, ShippingFee = 7 };
            PackageBills.Apply(o, b, i, bills.Count);
            return o;
        }).ToList();

        Assert.Equal([3m, 3m, 5m], orders.Select(o => o.WeightKg ?? 0));
        Assert.Equal([10m, 20m, 35m], orders.Select(o => o.GoodsValue ?? 0));
        Assert.Equal([7m, 0m, 0m], orders.Select(o => o.ShippingFee ?? 0));
        Assert.All(orders, o => Assert.Equal(1, o.Pieces));
        Assert.All(bills.SelectMany(b => b.Items), i => Assert.Null(i.Package));
    }

    [Fact]
    public void Invoice_chua_khai_du_tung_kien_thi_khong_tach()
    {
        Assert.NotNull(PackageBills.Problem([Package(2, 1)], [Item(null, 10)]));
        Assert.NotNull(PackageBills.Problem([Package(2, 1)], [Item(1, 10)]));
        Assert.NotNull(PackageBills.Problem([], []));
        Assert.Null(PackageBills.Problem([Package(2, 1)], [])); // chưa khai invoice vẫn in được
    }
}
