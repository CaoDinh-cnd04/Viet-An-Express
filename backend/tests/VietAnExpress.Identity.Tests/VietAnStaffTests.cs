using Microsoft.IdentityModel.JsonWebTokens;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Auth;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.Identity.Shared;
using VietAnExpress.Identity.VietAnStaff;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Results;
using Xunit;

namespace VietAnExpress.Identity.Tests;

/// <summary>Nhân viên Việt An (dbo.USERS) đăng nhập portal, chọn khách trong phạm vi rồi làm thay khách.</summary>
public class VietAnStaffTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const int AgentId = 7;
    private const string AgentPassword = "246810";
    private const long OtherCustomerId = 200877;

    private static IdentityFixture Fixture(bool viewAll = false, int managerOfCustomer = AgentId)
    {
        var f = new IdentityFixture();
        var agent = new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", viewAll, AgentPassword, "vo.hanh@vietanexpress.com.vn");
        f.Customers.Setup(c => c.FindVietAnUsersAsync("vo.hanh", It.IsAny<CancellationToken>())).ReturnsAsync([agent]);
        f.Customers.Setup(c => c.GetVietAnUserAsync(AgentId, It.IsAny<CancellationToken>())).ReturnsAsync(agent);
        f.Customers.Setup(c => c.GetAccountManagerAsync(IdentityFixture.CustomerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AccountManager(managerOfCustomer, "x", "X", null, null, null, true));
        // Phạm vi: khách thuộc nhân viên theo Staff_ID / SubTer (CustomerScope) — ở test coi như theo người phụ trách.
        f.Customers.Setup(c => c.IsCustomerOfStaffAsync(IdentityFixture.CustomerId, It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((long _, int staff, CancellationToken _) => staff == managerOfCustomer);
        f.Customers.Setup(c => c.GetByIdAsync(OtherCustomerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CustomerSummary(OtherCustomerId, "SCS", "SCS CO., LTD", null, null, null, null, null));
        return f;
    }

    private static VietAnOtpDayPass DayPass(IdentityFixture f) => new(f.Tokens, f.Clock);

    private static VietAnLoginHandler Login(IdentityFixture f, bool development = false)
    {
        f.Environment.SetupGet(e => e.EnvironmentName).Returns(development ? Environments.Development : Environments.Production);
        return new(f.Customers.Object, f.LoginGuard, f.VietAnOtps, Mailer(f), NullLogger<VietAnLoginHandler>.Instance, f.Sessions, DayPass(f), f.VietAnSessions);
    }

    private static VietAnOtpMailer Mailer(IdentityFixture f) =>
        new(f.VietAnOtps, f.Email, new EmailCompany("Việt An Express", null, null, null, null), f.Environment.Object, NullLogger<VietAnOtpMailer>.Instance);

    private static SetVietAnOtpEmailHandler SetEmail(IdentityFixture f) => new(f.Customers.Object, f.LoginGuard, f.VietAnOtps, Mailer(f));

    private static VerifyVietAnOtpHandler Verify(IdentityFixture f) => new(f.Customers.Object, f.Sessions, f.LoginGuard, f.VietAnOtps, DayPass(f), NullLogger<VerifyVietAnOtpHandler>.Instance);

    /// <summary>Mã OTP trong email vừa gửi (dòng "...là: 123456").</summary>
    private static string SentCode(IdentityFixture f) => Regex.Match(f.Email.Sent[^1].Body, @"bạn:\s+(\d{6})").Groups[1].Value;

    /// <summary>Đăng nhập đủ 2 bước: mật khẩu → mã OTP trong email.</summary>
    private static async Task<Result<AuthSession>> SignIn(IdentityFixture f, bool remember = false)
    {
        var challenge = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, remember), Ct)).Value.Challenge!;
        return await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.ChallengeId, SentCode(f)), Ct);
    }

    /// <summary>Request tiếp theo mang token của phiên nhân viên (đọc claim như HttpCurrentUser).</summary>
    private static ActAsCustomerHandler ActAs(IdentityFixture f, AuthSession session)
    {
        var jwt = new JsonWebToken(session.AccessToken);
        f.CurrentUser.SetupGet(u => u.VietAnUserId).Returns(int.Parse(jwt.GetClaim(VaClaimTypes.VietAnUserId).Value));
        return new ActAsCustomerHandler(f.Customers.Object, f.Sessions, f.Tokens, f.CurrentUser.Object);
    }

    [Fact]
    public async Task Dang_nhap_bang_USERS_chua_gan_khach_chi_co_quyen_chon_khach()
    {
        await using var f = Fixture();
        var result = await SignIn(f);
        Assert.True(result.IsSuccess);
        var user = result.Value.User;
        Assert.Equal((AccountTypes.VietAn, 0L, "Võ Hạnh"), (user.AccountType, user.CustomerId, user.AgentName));
        Assert.Equal([IdentityPermissions.ActForCustomer, IdentityPermissions.ManageSupportRequests, VietAnExpress.Shipments.Contracts.ShipmentsPermissions.ManagedOrders], user.Permissions);
        var jwt = new JsonWebToken(result.Value.AccessToken);
        Assert.Equal("7", jwt.GetClaim(VaClaimTypes.VietAnUserId).Value);
        // Chưa chọn khách → không có claim mã khách, không chạm dữ liệu khách nào.
        Assert.False(jwt.TryGetClaim(VaClaimTypes.CustomerId, out _));
    }

    private static CreateNewCustomerHandler CreateNew(IdentityFixture f, AuthSession session)
    {
        ActAs(f, session); // đặt VietAnUserId của request theo token phiên
        return new CreateNewCustomerHandler(f.Customers.Object, f.Sessions, f.Tokens, f.CurrentUser.Object);
    }

    [Fact]
    public async Task Tao_khach_moi_chua_luu_khong_tao_dong_TCustomer_den_khi_luu_lan_dau()
    {
        // 08/12/2026: bấm "Tạo khách mới" chỉ cấp phiên "khách mới chưa lưu"; CustomerID cấp lúc lưu nháp / in đầu tiên (đúng thứ tự tạo khách).
        await using var f = Fixture();
        var login = (await SignIn(f, remember: true)).Value;
        var pending = await CreateNew(f, login).Handle(new CreateNewCustomerCommand(login.RefreshToken, Deferred: true), Ct);
        Assert.True(pending.IsSuccess);
        var user = pending.Value.User;
        Assert.Equal((0L, true, true, true), (user.CustomerId, user.PendingNewCustomer, user.NewCustomer, user.SalesPending));
        Assert.Contains("shipments.create", user.Permissions);
        Assert.Contains("shipments.issue-bill", user.Permissions);
        Assert.All(IdentityPermissions.AdminOnly, p => Assert.DoesNotContain(p, user.Permissions)); // không vào nhóm Tài khoản
        // Không có claim mã khách → mọi API dữ liệu khách từ chối, không ghi nhầm khách 0.
        Assert.False(new JsonWebToken(pending.Value.AccessToken).TryGetClaim(VaClaimTypes.CustomerId, out _));
        f.Customers.Verify(c => c.CreateNewCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.True(pending.Value.IsPersistent);

        // Làm mới phiên (5 phút / lần) giữ trạng thái chưa lưu.
        var renewed = await f.Refresh.Handle(new RefreshSessionCommand(pending.Value.RefreshToken), Ct);
        Assert.True(renewed.Value.User.PendingNewCustomer);
        Assert.Contains("shipments.create", renewed.Value.User.Permissions);

        // Lưu lần đầu: web gọi không deferred → tạo dòng, phiên làm thay khách đó; làm mới không còn "chưa lưu".
        f.Customers.Setup(c => c.CreateNewCustomerAsync(AgentId, It.IsAny<CancellationToken>())).ReturnsAsync(IdentityFixture.CustomerId);
        var created = await CreateNew(f, renewed.Value).Handle(new CreateNewCustomerCommand(renewed.Value.RefreshToken), Ct);
        Assert.Equal((IdentityFixture.CustomerId, false), (created.Value.User.CustomerId, created.Value.User.PendingNewCustomer));
        f.Customers.Verify(c => c.CreateNewCustomerAsync(AgentId, It.IsAny<CancellationToken>()), Times.Once);
        var after = await f.Refresh.Handle(new RefreshSessionCommand(created.Value.RefreshToken), Ct);
        Assert.Equal((IdentityFixture.CustomerId, false), (after.Value.User.CustomerId, after.Value.User.PendingNewCustomer));
    }

    [Fact]
    public async Task Luu_lan_dau_ma_SDT_trung_khach_da_co_thi_khong_tao_dong()
    {
        await using var f = Fixture();
        var login = (await SignIn(f)).Value;
        var pending = (await CreateNew(f, login).Handle(new CreateNewCustomerCommand(login.RefreshToken, Deferred: true), Ct)).Value;
        f.Customers.Setup(c => c.FindDuplicateCustomerAsync(0, "0977714964", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DuplicateCustomer(new CustomerSummary(OtherCustomerId, "SCS", "SCS CO., LTD", null, null, null, null, null), "sale.a"));
        var result = await CreateNew(f, pending).Handle(new CreateNewCustomerCommand(pending.RefreshToken, Phone: "0977714964"), Ct);
        Assert.Equal("CUSTOMER_EXISTS", result.Error.Code);
        f.Customers.Verify(c => c.CreateNewCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Sale_tao_khach_moi_chua_luu_thi_tu_la_NV_kinh_doanh()
    {
        await using var f = Fixture();
        var sale = new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, AgentPassword, "vo.hanh@vietanexpress.com.vn", IsSales: true);
        f.Customers.Setup(c => c.FindVietAnUsersAsync("vo.hanh", It.IsAny<CancellationToken>())).ReturnsAsync([sale]);
        f.Customers.Setup(c => c.GetVietAnUserAsync(AgentId, It.IsAny<CancellationToken>())).ReturnsAsync(sale);
        var login = (await SignIn(f)).Value;
        var user = (await CreateNew(f, login).Handle(new CreateNewCustomerCommand(login.RefreshToken, Deferred: true), Ct)).Value.User;
        Assert.Equal((false, false, AgentId, "Võ Hạnh"), (user.SalesPending, user.ManagerPending, user.ManagerId, user.ManagerName));
    }

    [Fact]
    public async Task Phien_lam_thay_khach_thuong_khong_bao_gio_la_khach_moi_chua_luu()
    {
        await using var f = Fixture();
        var login = (await SignIn(f)).Value;
        var acted = (await ActAs(f, login).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, login.RefreshToken), Ct)).Value;
        Assert.False(acted.User.PendingNewCustomer);
        Assert.False((await f.Refresh.Handle(new RefreshSessionCommand(acted.RefreshToken), Ct)).Value.User.PendingNewCustomer);
        // Phiên nhân viên chưa chọn khách cũng vậy.
        Assert.False((await f.Refresh.Handle(new RefreshSessionCommand(login.RefreshToken), Ct)).Value.User.PendingNewCustomer);
    }

    [Fact]
    public async Task Sai_mat_khau_nhan_vien_bi_tu_choi()
    {
        await using var f = Fixture();
        var result = await Login(f).Handle(new VietAnLoginCommand("vo.hanh", "sai", false), Ct);
        Assert.Equal(AuthErrors.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task Chon_khach_minh_phu_trach_thi_co_moi_quyen_tai_khoan_chinh_tru_nhom_tai_khoan()
    {
        await using var f = Fixture();
        var login = (await SignIn(f, remember: true)).Value;
        var acted = await ActAs(f, login).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, login.RefreshToken), Ct);
        Assert.True(acted.IsSuccess);
        var user = acted.Value.User;
        Assert.Equal((IdentityFixture.CustomerId, "SaigonbayHN", true, "vo.hanh"), (user.CustomerId, user.CustomerCode, user.IsAdmin, user.AgentUserName));
        Assert.Contains("shipments.view", user.Permissions);
        Assert.Contains(IdentityPermissions.ManageSupportRequests, user.Permissions);
        // Nhóm Tài khoản của khách (MyTracking, tài khoản con, đổi mật khẩu) không dành cho nhân viên Việt An.
        Assert.All(IdentityPermissions.AdminOnly, p => Assert.DoesNotContain(p, user.Permissions));
        Assert.True(acted.Value.IsPersistent); // giữ "ghi nhớ" của phiên đăng nhập
        var jwt = new JsonWebToken(acted.Value.AccessToken);
        Assert.Equal((IdentityFixture.CustomerId.ToString(), "7"), (jwt.GetClaim(VaClaimTypes.CustomerId).Value, jwt.GetClaim(VaClaimTypes.VietAnUserId).Value));
        // Mật khẩu khách không đổi.
        Assert.Equal(IdentityFixture.Password, f.StoredPassword());

        // "Về trang quản trị": bỏ khách đang làm → phiên nhân viên chưa gắn khách, không còn tạo đơn / book bill.
        var back = await ActAs(f, acted.Value).Handle(new ActAsCustomerCommand(0, acted.Value.RefreshToken), Ct);
        Assert.True(back.IsSuccess);
        Assert.Equal((0L, ""), (back.Value.User.CustomerId, back.Value.User.CustomerCode));
        Assert.DoesNotContain("shipments.create", back.Value.User.Permissions);
        Assert.Contains("vietan.orders", back.Value.User.Permissions);
        Assert.True(back.Value.IsPersistent);
    }

    [Fact]
    public async Task Khach_khong_do_minh_phu_trach_thi_khong_chon_duoc_tru_khi_xem_moi_khach()
    {
        await using (var f = Fixture(managerOfCustomer: 99))
        {
            var login = (await SignIn(f)).Value;
            var acted = await ActAs(f, login).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, login.RefreshToken), Ct);
            Assert.Equal(VietAnStaffErrors.CustomerOutOfScope, acted.Error);
        }
        await using (var f = Fixture(viewAll: true, managerOfCustomer: 99))
        {
            var login = (await SignIn(f)).Value;
            var acted = await ActAs(f, login).Handle(new ActAsCustomerCommand(OtherCustomerId, login.RefreshToken), Ct);
            Assert.True(acted.IsSuccess);
        }
    }

    [Fact]
    public async Task Tai_khoan_khach_khong_goi_duoc_chon_khach()
    {
        await using var f = Fixture();
        var customer = (await f.Login.Handle(new LoginCommand(IdentityFixture.UserName, IdentityFixture.Password, false), Ct)).Value;
        var handler = new ActAsCustomerHandler(f.Customers.Object, f.Sessions, f.Tokens, f.CurrentUser.Object);
        var acted = await handler.Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, customer.RefreshToken), Ct);
        Assert.Equal(VietAnStaffErrors.VietAnOnly, acted.Error);
    }

    [Fact]
    public async Task Lam_moi_phien_giu_khach_doi_nguoi_phu_trach_thi_ve_chua_chon_khach_doi_mat_khau_thi_dang_xuat()
    {
        await using var f = Fixture();
        var login = (await SignIn(f)).Value;
        var acted = (await ActAs(f, login).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, login.RefreshToken), Ct)).Value;

        var renewed = await f.Refresh.Handle(new RefreshSessionCommand(acted.RefreshToken), Ct);
        Assert.Equal((IdentityFixture.CustomerId, AccountTypes.VietAn), (renewed.Value.User.CustomerId, renewed.Value.User.AccountType));

        f.Customers.Setup(c => c.GetAccountManagerAsync(IdentityFixture.CustomerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AccountManager(99, "khac", "Khác", null, null, null, true));
        f.Customers.Setup(c => c.IsCustomerOfStaffAsync(IdentityFixture.CustomerId, It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var reassigned = await f.Refresh.Handle(new RefreshSessionCommand(acted.RefreshToken), Ct);
        Assert.Equal(0L, reassigned.Value.User.CustomerId);

        f.Customers.Setup(c => c.GetVietAnUserAsync(AgentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, "mat-khau-moi"));
        Assert.Equal(AuthErrors.SessionExpired, (await f.Refresh.Handle(new RefreshSessionCommand(acted.RefreshToken), Ct)).Error);
    }

    [Fact]
    public async Task Dung_mat_khau_chua_vao_duoc_phai_nhap_OTP_gui_email()
    {
        await using var f = Fixture();
        var challenge = await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct);
        Assert.True(challenge.IsSuccess);
        Assert.Equal("vo***@vietanexpress.com.vn", challenge.Value.Challenge!.Email);
        var mail = Assert.Single(f.Email.Sent);
        Assert.Equal(["vo.hanh@vietanexpress.com.vn"], mail.To);

        // Sai mã → từ chối; mã đúng dùng 1 lần.
        Assert.Equal(VietAnStaffErrors.OtpWrong, (await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.Value.Challenge!.ChallengeId, "000000" == SentCode(f) ? "111111" : "000000"), Ct)).Error);
        Assert.True((await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.Value.Challenge!.ChallengeId, SentCode(f)), Ct)).IsSuccess);
        Assert.Equal(VietAnStaffErrors.OtpExpired, (await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.Value.Challenge!.ChallengeId, SentCode(f)), Ct)).Error);
    }

    [Fact]
    public async Task Ma_OTP_het_han_sau_5_phut_va_gui_lai_thi_ma_cu_mat_hieu_luc()
    {
        await using var f = Fixture();
        var first = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
        var firstCode = SentCode(f);
        var second = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
        Assert.Equal(VietAnStaffErrors.OtpExpired, (await Verify(f).Handle(new VerifyVietAnOtpCommand(first.ChallengeId, firstCode), Ct)).Error);

        f.Clock.Now += VietAnOtpStore.Lifetime + TimeSpan.FromSeconds(1);
        Assert.Equal(VietAnStaffErrors.OtpExpired, (await Verify(f).Handle(new VerifyVietAnOtpCommand(second.ChallengeId, SentCode(f)), Ct)).Error);
    }

    [Fact]
    public async Task Sai_OTP_5_lan_thi_huy_ma_va_khoa_tam_ten_dang_nhap()
    {
        await using var f = Fixture();
        var challenge = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
        var wrong = SentCode(f) == "000000" ? "111111" : "000000";
        for (var i = 0; i < VietAnOtpStore.MaxFailures; i++)
            await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.ChallengeId, wrong), Ct);
        Assert.Equal(VietAnStaffErrors.OtpExpired, (await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.ChallengeId, SentCode(f)), Ct)).Error);
        Assert.Equal("LOGIN_LOCKED", (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Error.Code);
    }

    [Fact]
    public async Task Nhan_vien_chua_co_email_tu_nhap_email_xac_nhan_bang_ma_roi_luu_vao_USERS()
    {
        await using var f = Fixture();
        var noEmail = new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, AgentPassword, "chua-co");
        f.Customers.Setup(c => c.FindVietAnUsersAsync("vo.hanh", It.IsAny<CancellationToken>())).ReturnsAsync([noEmail]);
        f.Customers.Setup(c => c.GetVietAnUserAsync(AgentId, It.IsAny<CancellationToken>())).ReturnsAsync(noEmail);

        // Đúng mật khẩu: chưa gửi mã, chờ nhập email.
        var first = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
        Assert.True(first.NeedEmail);
        Assert.Empty(f.Email.Sent);

        Assert.Equal(VietAnStaffErrors.InvalidOtpEmail, (await SetEmail(f).Handle(new SetVietAnOtpEmailCommand(first.ChallengeId, "a@b.vn; c@d.vn"), Ct)).Error);
        var sent = (await SetEmail(f).Handle(new SetVietAnOtpEmailCommand(first.ChallengeId, " hanh.vo@gmail.com "), Ct)).Value;
        Assert.False(sent.NeedEmail);
        Assert.Equal(["hanh.vo@gmail.com"], f.Email.Sent[^1].To);

        Assert.True((await Verify(f).Handle(new VerifyVietAnOtpCommand(sent.ChallengeId, SentCode(f)), Ct)).IsSuccess);
        f.Customers.Verify(c => c.SetVietAnUserEmailAsync(AgentId, "hanh.vo@gmail.com", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Xoa_email_trong_USERS_thi_lan_sau_van_hoi_email_du_trinh_duyet_da_nhap_OTP_hom_nay()
    {
        await using var f = Fixture();
        var dayPass = (await SignIn(f)).Value.OtpDayPass!.Token;
        // Cookie còn hạn, email vẫn như cũ → vào thẳng.
        Assert.NotNull((await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false, dayPass), Ct)).Value.Session);

        f.Customers.Setup(c => c.FindVietAnUsersAsync("vo.hanh", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, AgentPassword, null)]);
        var outcome = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false, dayPass), Ct)).Value;
        Assert.Null(outcome.Session);
        Assert.True(outcome.Challenge!.NeedEmail);
    }

    [Fact]
    public async Task Tai_khoan_da_co_email_khong_tu_doi_email_va_dang_nhap_thuong_khong_ghi_USERS()
    {
        await using var f = Fixture();
        var challenge = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
        Assert.False(challenge.NeedEmail);
        Assert.Equal(VietAnStaffErrors.OtpEmailAlreadySet,
            (await SetEmail(f).Handle(new SetVietAnOtpEmailCommand(challenge.ChallengeId, "ke.gian@gmail.com"), Ct)).Error);
        Assert.True((await Verify(f).Handle(new VerifyVietAnOtpCommand(challenge.ChallengeId, SentCode(f)), Ct)).IsSuccess);
        f.Customers.Verify(c => c.SetVietAnUserEmailAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("vietan.vax016@vietanexpress.com")]   // email công ty (Outlook / Microsoft 365)
    [InlineData("sale4@vietanexpress.com.vn")]
    [InlineData("Hieu.Le@VietAnExpress.com")]
    [InlineData("nhanvien@outlook.com")]
    [InlineData("nhanvien@hotmail.com")]
    [InlineData("ten.ho_99@live.com.vn")]
    public void Nhan_vien_tu_nhap_email_cong_ty_outlook_deu_hop_le(string email) => Assert.True(VietAnOtp.IsSingleEmail(email));

    [Theory]
    [InlineData("a@b.vn; c@d.vn")]
    [InlineData("abc")]
    [InlineData("abc@")]
    [InlineData("abc@outlook")]
    [InlineData("a@@outlook.com")]
    public void Email_tu_nhap_sai_dang_bi_tu_choi(string email) => Assert.False(VietAnOtp.IsSingleEmail(email));

    [Fact]
    public void Che_bot_email_va_lay_dia_chi_dau()
    {
        Assert.Equal("th***@gmail.com", VietAnOtp.Mask("thanhtan.vietan@gmail.com"));
        Assert.Equal("a***@x.vn", VietAnOtp.Mask("a@x.vn"));
        Assert.Equal("a@x.vn", VietAnOtp.ValidEmail(" a@x.vn; b@y.vn"));
        Assert.Null(VietAnOtp.ValidEmail("@x"));
    }

    [Fact]
    public void Mat_khau_nhan_vien_so_nhu_phan_mem_cu_md5_hoac_chu_tho()
    {
        var stored = VietAnOtp.LegacyMd5("Hanh2468");
        Assert.Contains('�', VietAnOtp.LegacyMd5("123456")); // byte băm lỗi thành "�" như dữ liệu USERS máy chủ
        Assert.True(VietAnOtp.PasswordMatches(stored, "Hanh2468"));
        Assert.False(VietAnOtp.PasswordMatches(stored, "hanh2468"));
        Assert.True(VietAnOtp.PasswordMatches("123456", "123456"));
        Assert.False(VietAnOtp.PasswordMatches("123456", "12345"));
        Assert.False(VietAnOtp.PasswordMatches("", ""));
    }

    [Fact]
    public void Mat_khau_md5_do_NET_Framework_sinh_ra_van_khop()
    {
        // Encoding.UTF8.GetString(MD5("pw12")) trên .NET Framework 4.x (phần mềm cũ ghi USERS): ít hơn .NET mới 1 ký tự "�" ở giữa.
        const string framework = "uSjO��-��d�\u000E�W�";
        Assert.NotEqual(framework, VietAnOtp.LegacyMd5("pw12"));
        Assert.True(VietAnOtp.PasswordMatches(framework, "pw12"));
        Assert.False(VietAnOtp.PasswordMatches(framework, "pw13"));
    }

    [Fact]
    public async Task Mat_khau_luu_md5_nhu_phan_mem_cu_van_gui_ma_otp()
    {
        var f = Fixture();
        f.Customers.Setup(c => c.FindVietAnUsersAsync("vo.hanh", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, VietAnOtp.LegacyMd5("Hanh2468"), "vo.hanh@vietanexpress.com.vn")]);
        Assert.True((await Login(f).Handle(new VietAnLoginCommand("vo.hanh", "Hanh2468", false), Ct)).IsSuccess);
        Assert.Equal(AuthErrors.InvalidCredentials, (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", "hanh246", false), Ct)).Error);
    }

    [Fact]
    public async Task Da_nhap_OTP_hom_nay_thi_dang_xuat_vao_lai_khong_hoi_ma()
    {
        await using var f = Fixture();
        var pass = (await SignIn(f)).Value.OtpDayPass!;
        var sent = f.Email.Sent.Count;

        var again = await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false, pass.Token), Ct);
        Assert.NotNull(again.Value.Session);
        Assert.Null(again.Value.Challenge);
        Assert.Equal(sent, f.Email.Sent.Count);

        // Cookie vẫn phải đi cùng đúng mật khẩu; trình duyệt chưa có cookie thì hỏi mã.
        Assert.Equal(AuthErrors.InvalidCredentials, (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", "sai", false, pass.Token), Ct)).Error);
        Assert.NotNull((await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge);
        Assert.NotNull((await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false, "gia-mao"), Ct)).Value.Challenge);
    }

    [Fact]
    public async Task Cookie_OTP_het_hieu_luc_khi_sang_ngay_moi_gio_Viet_Nam_hoac_doi_mat_khau()
    {
        await using var f = Fixture();
        var agent = new VietAnUserLogin(AgentId, "vo.hanh", "Võ Hạnh", false, AgentPassword, null);
        f.Clock.Now = new DateTimeOffset(2026, 11, 9, 16, 59, 0, TimeSpan.Zero); // 23:59 ngày 09/11 giờ Việt Nam
        var pass = DayPass(f).Issue(agent);
        Assert.Equal(new DateTimeOffset(2026, 11, 9, 17, 0, 0, TimeSpan.Zero), pass.ExpiresAt);
        Assert.True(DayPass(f).IsValid(pass.Token, agent));
        Assert.False(DayPass(f).IsValid(pass.Token, agent with { Id = 8 }));
        Assert.False(DayPass(f).IsValid(pass.Token, agent with { Password = "moi" }));

        f.Clock.Now += TimeSpan.FromMinutes(2); // 00:01 ngày 10/11
        Assert.False(DayPass(f).IsValid(pass.Token, agent));
    }

    [Fact]
    public async Task Dang_nhap_may_moi_thi_may_cu_bi_da_ra()
    {
        await using var f = Fixture();
        VerifyVietAnOtpHandler OneSession() => new(f.Customers.Object, f.Sessions, f.LoginGuard, f.VietAnOtps, DayPass(f), NullLogger<VerifyVietAnOtpHandler>.Instance, f.VietAnSessions);
        async Task<AuthSession> SignInOn()
        {
            var challenge = (await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge!;
            return (await OneSession().Handle(new VerifyVietAnOtpCommand(challenge.ChallengeId, SentCode(f)), Ct)).Value;
        }

        var deviceA = await SignInOn();
        Assert.True((await f.Refresh.Handle(new RefreshSessionCommand(deviceA.RefreshToken), Ct)).IsSuccess);

        var deviceB = await SignInOn();
        // Máy A: không làm mới phiên, không chọn khách được nữa; máy B dùng bình thường.
        Assert.Equal(AuthErrors.SessionExpired, (await f.Refresh.Handle(new RefreshSessionCommand(deviceA.RefreshToken), Ct)).Error);
        Assert.Equal(AuthErrors.SessionExpired,
            (await ActAs(f, deviceA).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, deviceA.RefreshToken), Ct)).Error);
        Assert.True((await f.Refresh.Handle(new RefreshSessionCommand(deviceB.RefreshToken), Ct)).IsSuccess);
        Assert.True((await ActAs(f, deviceB).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, deviceB.RefreshToken), Ct)).IsSuccess);
    }

    [Fact]
    public async Task Tai_khoan_dung_chung_khong_hoi_OTP_va_nhieu_may_cung_dang_nhap()
    {
        // 13/11/2026: vietan.hue (ghi cứng ở VietAnSharedAccounts) — đúng mật khẩu USERS là vào luôn, máy sau không đá máy trước.
        await using var f = Fixture();
        const int hueId = 9;
        var hue = new VietAnUserLogin(hueId, "vietan.hue", "Việt An Huế", false, "hue-pass", "hue@vietanexpress.com.vn");
        f.Customers.Setup(c => c.FindVietAnUsersAsync("vietan.hue", It.IsAny<CancellationToken>())).ReturnsAsync([hue]);
        f.Customers.Setup(c => c.GetVietAnUserAsync(hueId, It.IsAny<CancellationToken>())).ReturnsAsync(hue);
        f.Customers.Setup(c => c.IsCustomerOfStaffAsync(IdentityFixture.CustomerId, hueId, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        async Task<AuthSession> SignInHue()
        {
            var outcome = (await Login(f).Handle(new VietAnLoginCommand("vietan.hue", "hue-pass", false), Ct)).Value;
            Assert.Null(outcome.Challenge);
            return outcome.Session!;
        }

        var deviceA = await SignInHue();
        var deviceB = await SignInHue();
        Assert.Empty(f.Email.Sent);
        foreach (var device in new[] { deviceA, deviceB })
        {
            Assert.True((await f.Refresh.Handle(new RefreshSessionCommand(device.RefreshToken), Ct)).IsSuccess);
            Assert.True((await ActAs(f, device).Handle(new ActAsCustomerCommand(IdentityFixture.CustomerId, device.RefreshToken), Ct)).IsSuccess);
        }

        // Sai mật khẩu vẫn bị từ chối; tài khoản khác vẫn phải OTP.
        Assert.Equal(AuthErrors.InvalidCredentials, (await Login(f).Handle(new VietAnLoginCommand("vietan.hue", "sai", false), Ct)).Error);
        Assert.NotNull((await Login(f).Handle(new VietAnLoginCommand("vo.hanh", AgentPassword, false), Ct)).Value.Challenge);
        Assert.True(VietAnSharedAccounts.IsShared(" VIETAN.HUE "));
        Assert.False(VietAnSharedAccounts.IsShared("vo.hanh"));
    }
}
