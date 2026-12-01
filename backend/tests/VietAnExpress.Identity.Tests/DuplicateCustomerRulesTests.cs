using VietAnExpress.Customers.NewCustomers;
using Xunit;

namespace VietAnExpress.Identity.Tests;

/// <summary>Khách mới trùng khách đã có (20/11/2026) — chỉ so số điện thoại (9 số cuối của từng số), không so tên.</summary>
public class DuplicateCustomerRulesTests
{
    [Theory]
    [InlineData("0939669111", "939669111")]
    [InlineData("+84 939 669 111", "939669111")]
    [InlineData("(+84) 939.669.111", "939669111")]
    [InlineData("028-3823-1234", "838231234")] // "-" trong 1 số
    public void Moi_cach_ghi_cung_1_so(string phone, string key) => Assert.Equal([key], DuplicateCustomerRules.PhoneKeys(phone));

    [Fact]
    public void O_ghi_nhieu_so_tach_tung_so()
    {
        Assert.Equal(["939669111", "886699382", "395265555"], DuplicateCustomerRules.PhoneKeys("0939669111- 0886699382 - 0395265555"));
        Assert.Equal(["909123456", "912345678"], DuplicateCustomerRules.PhoneKeys("0909 123 456 / 0912 345 678"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("+84")]
    [InlineData("123456")] // quá ngắn, dễ trùng nhầm
    public void So_trong_hoac_qua_ngan_khong_so(string? phone) => Assert.Empty(DuplicateCustomerRules.PhoneKeys(phone));

    [Fact]
    public void Trung_khi_co_chung_1_so()
    {
        var keys = DuplicateCustomerRules.PhoneKeys("+84 395 265 555");
        Assert.True(DuplicateCustomerRules.SamePhone(keys, "(+84) 395265555 - 0939669111- 0886699382"));
        Assert.False(DuplicateCustomerRules.SamePhone(keys, "0939669111"));
        Assert.False(DuplicateCustomerRules.SamePhone([], "0939669111"));
    }
}
