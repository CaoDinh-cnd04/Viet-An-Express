using VietAnExpress.Shipments.Printing;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Cân trên bill A4: ít nhất 1 số lẻ như hệ thống cũ, Ecommerce (làm tròn 0,01 kg) in đủ 2 số lẻ — 11/11/2026.</summary>
public class BillWeightFormatTests
{
    [Theory]
    [InlineData(33, "33.0")]
    [InlineData(19.5, "19.5")]
    [InlineData(3.22, "3.22")]
    [InlineData(0.85, "0.85")]
    [InlineData(1, "1.0")]
    public void Can_in_toi_thieu_1_so_le_co_so_le_thu_2_thi_in_du(double kg, string expected) =>
        Assert.Equal(expected, BillA4.Kg1((decimal)kg));

    [Fact]
    public void Dong_kich_thuoc_giu_du_quy_doi_ecommerce()
    {
        var html = OrderDocumentRenderer.Render(PrintDocs.BillA4,
            [new OrderPrintModel(new OrderData.LegacyOrder { Id = 1, OrderNumber = 1, ServiceName = "Ecommerce|SING POST", Pieces = 1, WeightKg = 1 }, [],
                [new PrintPackage(1, 20, 35, 23, 1, StoredVolumeKg: 3.22m)])], new CompanyInfo(), new DateTime(2026, 11, 11));
        Assert.Contains("=<b>3.22</b>", html);
    }
}
