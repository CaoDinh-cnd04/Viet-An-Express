using VietAnExpress.Shipments.OrderData;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class ShipperTaxIdRuleTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("0310278855", true)]
    [InlineData("0310278855-001", true)]
    [InlineData("079201012345", true)]
    [InlineData("NN-C1234567", true)]
    [InlineData("HJHAKUSDNMDSI", false)]
    [InlineData("123456789", false)] // CMND cũ 9 số
    [InlineData("03102788551", false)]
    [InlineData("C1234567", false)] // hộ chiếu thiếu NN-
    [InlineData("nn-c1234567", false)] // chưa chuẩn hóa
    public void Kiem_tra_dinh_dang_MST_CCCD_ho_chieu(string value, bool valid) =>
        Assert.Equal(valid, ShipperTaxIdRule.Valid(value, null));

    [Fact]
    public void Gia_tri_dung_nhu_ho_so_khach_cu_thi_de_nguyen()
    {
        Assert.True(ShipperTaxIdRule.Valid("MST cũ 123", "MST cũ 123"));
        Assert.False(ShipperTaxIdRule.Valid("MST khác", "MST cũ 123"));
    }

    [Fact]
    public void Chuan_hoa_gia_tri_tu_file_Excel()
    {
        Assert.Equal("NN-C1234567", ShipperTaxIdRule.Normalize("nn- c123 4567"));
        Assert.Equal("0310278855-001", ShipperTaxIdRule.Normalize(" 0310278855 - 001 "));
        Assert.Null(ShipperTaxIdRule.Normalize(null));
    }
}
