using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.DeveloperPortal;
using VietAnExpress.Shipments.OpenApi;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class DevPortalAuthTests
{
    private static readonly OpenApiSecrets Secrets = new(Options.Create(new OpenApiOptions { SecretKey = Convert.ToBase64String(new byte[32]) }));
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Mat_khau_bam_va_kiem_tra()
    {
        var hash = DevPasswords.Hash("Abc12345");
        Assert.StartsWith("v1$120000$", hash);
        Assert.True(DevPasswords.Verify(hash, "Abc12345"));
        Assert.False(DevPasswords.Verify(hash, "abc12345"));
        Assert.False(DevPasswords.Verify(null, "Abc12345"));
        Assert.False(DevPasswords.Verify("v1$x$y$z", "Abc12345"));
    }

    [Fact]
    public void Mat_khau_tam_12_ky_tu_khong_chu_de_nham()
    {
        var p = DevPasswords.Temporary();
        Assert.Equal(12, p.Length);
        Assert.DoesNotContain(p, c => "0O1lI".Contains(c));
    }

    [Theory]
    [InlineData("Abc12345", true)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    [InlineData("Ab1", false)]
    public void Mat_khau_du_manh(string password, bool ok) => Assert.Equal(ok, ChangeDevPasswordHandler.Strong(password));

    [Fact]
    public void Phien_doc_lai_duoc_va_het_han()
    {
        var hash = DevPasswords.Hash("Abc12345");
        var token = DevSessionToken.Create(Secrets, 7, hash, Now.AddHours(8));
        Assert.Equal((7, DevPasswords.Stamp(hash)), DevSessionToken.Read(Secrets, token, Now));
        Assert.Null(DevSessionToken.Read(Secrets, token, Now.AddHours(9)));
    }

    [Fact]
    public void Phien_sua_noi_dung_thi_hong()
    {
        var token = DevSessionToken.Create(Secrets, 7, "h", Now.AddHours(8));
        var forged = DevSessionToken.Create(Secrets, 8, "h", Now.AddHours(8));
        Assert.Null(DevSessionToken.Read(Secrets, forged.Split('.')[0] + "." + token.Split('.')[1], Now));
        Assert.Null(DevSessionToken.Read(Secrets, "abc", Now));
        Assert.Null(DevSessionToken.Read(Secrets, null, Now));
    }

    [Fact]
    public void Doi_mat_khau_thi_dau_phien_doi() =>
        Assert.NotEqual(DevPasswords.Stamp(DevPasswords.Hash("Abc12345")), DevPasswords.Stamp(DevPasswords.Hash("Abc12345")));

    [Fact]
    public void Sai_5_lan_thi_khoa_15_phut()
    {
        var clock = new Clock(Now);
        var guard = new DevLoginGuard(clock);
        for (var i = 0; i < 4; i++) guard.Fail("VA1");
        Assert.Null(guard.LockedUntil("va1"));
        guard.Fail("VA1");
        Assert.Equal(Now.AddMinutes(15), guard.LockedUntil("va1"));
        clock.Value = Now.AddMinutes(16);
        Assert.Null(guard.LockedUntil("VA1"));
    }

    [Fact]
    public void Sai_ra_ngoai_15_phut_thi_dem_lai()
    {
        var clock = new Clock(Now);
        var guard = new DevLoginGuard(clock);
        for (var i = 0; i < 4; i++) guard.Fail("VA1");
        clock.Value = Now.AddMinutes(20);
        guard.Fail("VA1");
        Assert.Null(guard.LockedUntil("VA1"));
    }

    private sealed class Clock(DateTimeOffset value) : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = value;
        public override DateTimeOffset GetUtcNow() => Value;
    }
}
