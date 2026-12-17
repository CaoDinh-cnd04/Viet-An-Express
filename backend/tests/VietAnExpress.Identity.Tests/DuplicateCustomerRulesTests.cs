using VietAnExpress.Customers.Contracts;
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

    [Theory]
    [InlineData("0907884828", "Nguyễn Văn B", "0901112223", "1 Lê Lợi", true)]
    [InlineData("0907884828", "Nguyễn Văn A", "0901112223", "9 Trần Phú", true)]   // trùng tên, khác địa chỉ
    [InlineData("0907884828", "NGUYEN VAN A", "0901112223", "1 lê lợi", false)]    // trùng tên + địa chỉ: đổi số
    [InlineData("0907884828", "Nguyễn Văn B", "+84 907 884 828", "9 Trần Phú", false)]
    [InlineData(null, "Nguyễn Văn B", "0901112223", "9 Trần Phú", false)]          // hồ sơ chưa ghi
    public void Nguoi_gui_khac_thi_tach_khach_moi(string? phone, string sender, string senderPhone, string address, bool expected) =>
        Assert.Equal(expected, DuplicateCustomerRules.IsOtherSender(
            new CustomerSummary(1, "1", "Nguyễn Văn A", null, null, phone, "1 Lê Lợi", null, IsNew: true),
            new NewCustomerInfo(sender, null, senderPhone, address, null, null)));
}
