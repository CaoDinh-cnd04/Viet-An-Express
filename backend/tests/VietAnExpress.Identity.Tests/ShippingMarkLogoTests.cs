using VietAnExpress.Identity.MyTracking;
using Xunit;

namespace VietAnExpress.Identity.Tests;

public class ShippingMarkLogoTests
{
    [Theory]
    [InlineData("2020_11_16_10_25_21_15.png", true)]
    [InlineData("a.b-c.JPG", true)]
    [InlineData("../web.config", false)]
    [InlineData("..\\a.png", false)]
    [InlineData("a b.png", false)]
    [InlineData("a.exe", false)]
    [InlineData(null, false)]
    public void Chi_nhan_ten_tep_an_toan(string? name, bool expected) =>
        Assert.Equal(expected, ShippingMarkLogos.IsSafeFileName(name));

    [Fact]
    public void Nhan_dang_anh_theo_chu_ky_tep()
    {
        byte[] png = [137, 80, 78, 71, 13, 10, 26, 10, 1];
        Assert.StartsWith("data:image/png;base64,", ShippingMarkLogos.ToDataUri(png));
        Assert.StartsWith("data:image/jpeg;base64,", ShippingMarkLogos.ToDataUri([0xff, 0xd8, 0xff, 1]));
        Assert.Null(ShippingMarkLogos.ToDataUri("<html>"u8.ToArray()));
        Assert.Null(ShippingMarkLogos.ToDataUri([]));
        Assert.Null(ShippingMarkLogos.ToDataUri([.. png, .. new byte[ShippingMarkLogos.MaxBytes]]));
    }
}
