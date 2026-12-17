using System.Net;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.OpenApi;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class OpenApiAuthRulesTests
{
    // Ví dụ ở web/docs/OPEN_API.md mục 4.2 — chữ ký tính độc lập bằng Python hmac.
    private const string DocSignature = "1e162d91843f292f1dadafb64d333df9e0a5f2e355b94f679b80c116b2c4847a";

    [Fact]
    public void Chu_ky_khop_vi_du_trong_tai_lieu()
    {
        var toSign = OpenApiAuthRules.StringToSign("1797483600000", "3f1c2a9e-8b7d-4c6e-9a1f-2b3c4d5e6f70", "post", "/open/v1/ping", "{\"hello\":\"world\"}");
        Assert.Equal("1797483600000\n3f1c2a9e-8b7d-4c6e-9a1f-2b3c4d5e6f70\nPOST\n/open/v1/ping\n{\"hello\":\"world\"}", toSign);
        Assert.Equal(DocSignature, OpenApiAuthRules.Sign("test_secret_123", toSign));
    }

    [Theory]
    [InlineData(DocSignature, true)]
    [InlineData("1E162D91843F292F1DADAFB64D333DF9E0A5F2E355B94F679B80C116B2C4847A", true)]
    [InlineData("0e162d91843f292f1dadafb64d333df9e0a5f2e355b94f679b80c116b2c4847a", false)]
    [InlineData("1e162d", false)]
    [InlineData(null, false)]
    public void So_chu_ky(string? given, bool ok) => Assert.Equal(ok, OpenApiAuthRules.SignatureMatches(DocSignature, given));

    [Theory]
    [InlineData(0, true)]
    [InlineData(-299, true)]
    [InlineData(299, true)]
    [InlineData(301, false)]
    [InlineData(-301, false)]
    public void Timestamp_lech_toi_da_5_phut(int offsetSeconds, bool ok)
    {
        var now = new DateTimeOffset(2026, 12, 17, 7, 0, 0, TimeSpan.Zero);
        var ts = now.AddSeconds(offsetSeconds).ToUnixTimeMilliseconds().ToString();
        Assert.Equal(ok, OpenApiAuthRules.TimestampFresh(ts, now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-1797483600000")]
    [InlineData("17974836.5")]
    public void Timestamp_sai_dang(string? ts) => Assert.False(OpenApiAuthRules.TimestampFresh(ts, DateTimeOffset.UtcNow));

    [Theory]
    [InlineData("3f1c2a9e-8b7d-4c6e-9a1f-2b3c4d5e6f70", true)]
    [InlineData("0123456789abcdef", true)]
    [InlineData("short", false)]
    [InlineData("has space 1234567890", false)]
    [InlineData(null, false)]
    public void Nonce(string? nonce, bool ok) => Assert.Equal(ok, OpenApiAuthRules.NonceValid(nonce));

    [Theory]
    [InlineData("VA201008", "VA201008", false)]
    [InlineData("VA201008-TEST", "VA201008", true)]
    [InlineData("va201008-test", "va201008", true)]
    public void Tach_tai_khoan_thu(string account, string expected, bool isTest)
    {
        var (baseAccount, test) = OpenApiAuthRules.SplitAccount(account);
        Assert.Equal(expected, baseAccount);
        Assert.Equal(isTest, test);
    }

    [Theory]
    [InlineData("203.0.113.10", true)]
    [InlineData("203.0.113.11", false)]
    [InlineData("198.51.100.77", true)]
    [InlineData("198.51.101.1", false)]
    [InlineData("::ffff:203.0.113.10", true)]
    [InlineData("2001:db8::5", true)]
    [InlineData("2001:db9::5", false)]
    public void IP_duoc_phep(string ip, bool ok) =>
        Assert.Equal(ok, OpenApiAuthRules.IpAllowed(["203.0.113.10", "198.51.100.0/24", "2001:db8::/32"], IPAddress.Parse(ip)));

    [Fact]
    public void Khong_khai_IP_thi_nhan_moi_IP() => Assert.True(OpenApiAuthRules.IpAllowed([], IPAddress.Parse("1.2.3.4")));

    [Theory]
    [InlineData("203.0.113.0/24", true)]
    [InlineData("2001:db8::/32", true)]
    [InlineData("203.0.113.0/33", false)]
    [InlineData("not-an-ip", false)]
    public void CIDR_hop_le(string cidr, bool ok) => Assert.Equal(ok, OpenApiAuthRules.CidrValid(cidr));

    [Fact]
    public void Ma_hoa_secret_giai_ma_lai_dung()
    {
        var secrets = new OpenApiSecrets(Options.Create(new OpenApiOptions { SecretKey = Convert.ToBase64String(new byte[32]) }));
        var secret = OpenApiSecrets.NewSecret();
        Assert.Equal(43, secret.Length);
        var cipher = secrets.Encrypt(secret);
        Assert.True(cipher.Length <= 256);
        Assert.Equal(secret, secrets.Decrypt(cipher));
        Assert.NotEqual(cipher, secrets.Encrypt(secret));
    }

    [Fact]
    public void Chua_cau_hinh_khoa_chu_thi_tat()
    {
        Assert.False(new OpenApiSecrets(Options.Create(new OpenApiOptions())).Enabled);
    }

    [Theory]
    [InlineData("Chuyên tuyến", "AU_AuPost", true)]
    [InlineData("chuyên tuyến", " au_aupost ", true)]
    [InlineData("Chuyên tuyến", "EU", false)]
    [InlineData("DHL", "AU_AuPost", false)]
    public void Hub_bat_buoc_ma_buu_chinh(string carrier, string hub, bool ok) =>
        Assert.Equal(ok, OpenApiRules.PostalCodeRequired(carrier, hub));

    [Fact]
    public void Gio_tra_khach_la_gio_Viet_Nam() =>
        Assert.Equal("2026-12-17T14:05:00+07:00", OpenApiRules.Iso(new DateTimeOffset(2026, 12, 17, 7, 5, 0, TimeSpan.Zero)));

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", "0123456789abcdef0123456789abcdef", true)]
    [InlineData("0123456789abcdef0123456789abcdef", "0123456789abcdef0123456789abcdeX", false)]
    [InlineData("ngan-qua", "ngan-qua", false)]
    [InlineData(null, "x", false)]
    public void Khoa_dich_vu_CRM(string? configured, string given, bool ok) =>
        Assert.Equal(ok, OpenApiCrmAuthHandler.KeyMatches(configured, given));
}
