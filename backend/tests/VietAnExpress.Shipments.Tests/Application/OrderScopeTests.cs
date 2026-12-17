using Microsoft.EntityFrameworkCore;
using Moq;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.Contracts;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Tài khoản con chỉ thấy vận đơn / nháp mình tạo; tài khoản chính thấy mọi đơn của khách.</summary>
public class OrderScopeTests
{
    private const long CustomerId = 201008;
    private const long StaffId = 7;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ShipmentsDbContext CreateDb() => new(new DbContextOptionsBuilder<ShipmentsDbContext>()
        .UseSqlServer("Server=localhost;Database=TranslationOnly;Integrated Security=True;Encrypt=True")
        .Options);

    private static ICurrentUser User(long? staffId, params string[] permissions) => User(staffId, null, permissions);

    private static ICurrentUser User(long? staffId, int? vietAnUserId, params string[] permissions)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.CustomerId).Returns(CustomerId);
        user.SetupGet(u => u.StaffId).Returns(staffId);
        user.SetupGet(u => u.VietAnUserId).Returns(vietAnUserId);
        user.Setup(u => u.HasPermission(It.IsAny<string>())).Returns<string>(permissions.Contains);
        return user.Object;
    }

    private static async Task<(OrderScope Scope, string Sql)> ScopeSqlAsync(ICurrentUser user)
    {
        using var db = CreateDb();
        var access = new OrderAccess(user, Mock.Of<ICustomersApi>());
        var scope = await access.ScopeAsync(Ct);
        return (scope, access.Apply(db.LegacyOrders, scope).ToQueryString());
    }

    [Fact]
    public async Task Tai_khoan_chinh_thay_moi_don_cua_khach()
    {
        var (scope, sql) = await ScopeSqlAsync(User(null));
        Assert.Equal(new OrderScope(CustomerId, null), scope);
        Assert.Contains("[CustomerID]", sql);
        Assert.DoesNotContain("[Customer_Staff_ID] =", sql);
    }

    [Fact]
    public async Task Nhan_vien_chi_thay_don_minh_tao()
    {
        var (scope, sql) = await ScopeSqlAsync(User(StaffId, ShipmentsPermissions.View));
        Assert.Equal(new OrderScope(CustomerId, StaffId), scope);
        Assert.Contains("[CustomerID]", sql);
        Assert.Contains("[Customer_Staff_ID] = @staffId", sql);
    }

    [Fact]
    public async Task Nhan_vien_chi_thay_nhap_minh_tao_nhap_nam_trong_MaVanDon_Status_0()
    {
        using var db = CreateDb();
        async Task<string> Where(ICurrentUser user)
        {
            var access = new OrderAccess(user, Mock.Of<ICustomersApi>());
            return access.Apply(db.Drafts(), await access.ScopeAsync(Ct)).ToQueryString();
        }
        Assert.Contains("[Customer_Staff_ID] =", await Where(User(StaffId)));
        Assert.DoesNotContain("[Customer_Staff_ID] =", await Where(User(null)));
        Assert.Contains("[OrderNumber] IS NULL", await Where(User(null))); // chưa có số bill = chưa in (08/12/2026, trước theo Status 0)
    }

    [Theory]
    [InlineData("2026-12-01", "2026-06-01")]
    [InlineData("2026-08-31", "2026-02-28")]
    [InlineData("2026-03-15", "2025-09-15")]
    public void Khach_chi_xem_don_6_thang_gan_nhat(string today, string start) =>
        Assert.Equal(DateTime.Parse(start), OrderAccess.CustomerHistoryStart(DateTime.Parse(today).AddHours(15)));

    [Theory]
    [InlineData("2026-12-01", "2023-12-01")]
    [InlineData("2028-02-29", "2025-02-28")]
    public void Nhan_vien_Viet_An_xem_don_3_nam_gan_nhat(string today, string start) =>
        Assert.Equal(DateTime.Parse(start), OrderAccess.StaffHistoryStart(DateTime.Parse(today).AddHours(9)));

    [Fact]
    public async Task Khach_xem_6_thang_nhan_vien_Viet_An_xem_3_nam()
    {
        using var db = CreateDb();
        async Task<string> Where(ICurrentUser user)
        {
            var access = new OrderAccess(user, Mock.Of<ICustomersApi>());
            var scope = await access.ScopeAsync(Ct);
            return access.WithinHistory(access.Apply(db.LegacyOrders, scope), scope).ToQueryString();
        }
        Assert.Contains("[CreateDate] >=", await Where(User(null)));
        Assert.Contains("[CreateDate] >=", await Where(User(StaffId)));
        var staffStart = OrderAccess.StaffHistoryStart(DateTime.Today).ToString("yyyy-MM-dd");
        Assert.Contains($"'{staffStart}", await Where(User(null, 42)));
        Assert.DoesNotContain($"'{staffStart}", await Where(User(null)));
    }

    [Fact]
    public async Task Quan_tri_Administrator_xem_don_khong_gioi_han_thoi_gian()
    {
        using var db = CreateDb();
        var customers = new Mock<ICustomersApi>();
        customers.Setup(c => c.GetVietAnUserAsync(42, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VietAnUserLogin(42, "admin", "Admin", true, "x", IsAdministrator: true));
        var access = new OrderAccess(User(null, 42), customers.Object);
        foreach (var managed in new[] { false, true })
        {
            var scope = await access.ScopeAsync(managed, Ct);
            Assert.True(scope.Administrator);
            Assert.DoesNotContain("[CreateDate] >=", access.WithinHistory(access.Apply(db.LegacyOrders, scope), scope).ToQueryString());
        }
    }

    [Fact]
    public void Nhan_vien_Viet_An_lam_thay_khach_ghi_CreateUser_ModifyUser_khach_tu_tao_ghi_0()
    {
        var byAgent = new LegacyOrder();
        new OrderAccess(User(null, 42), Mock.Of<ICustomersApi>()).StampCreator(byAgent);
        Assert.Equal((0L, 42, 42), (byAgent.CustomerStaffId!.Value, byAgent.CreateUser!.Value, byAgent.ModifyUser!.Value));

        // Khách sửa / in nháp nhân viên đã tạo: người tạo giữ nguyên, người sửa = 0.
        new OrderAccess(User(null), Mock.Of<ICustomersApi>()).StampModifier(byAgent);
        Assert.Equal((42, 0), (byAgent.CreateUser!.Value, byAgent.ModifyUser!.Value));

        var byCustomer = new LegacyOrder();
        new OrderAccess(User(StaffId), Mock.Of<ICustomersApi>()).StampCreator(byCustomer);
        Assert.Equal((StaffId, 0, 0), (byCustomer.CustomerStaffId!.Value, byCustomer.CreateUser!.Value, byCustomer.ModifyUser!.Value));
    }

    // ---------- Nhân viên Việt An: đơn mọi khách mình phụ trách (/vietan/orders) ----------

    private static async Task<(OrderScope Scope, string Sql)> ManagedSqlAsync(int? agentId, bool viewAll)
    {
        var customers = new Mock<ICustomersApi>();
        customers.Setup(c => c.GetVietAnUserAsync(55, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VietAnUserLogin(55, "nv", "Nhân viên", viewAll, "x"));
        customers.Setup(c => c.GetCustomerIdsOfManagerAsync(55, It.IsAny<CancellationToken>())).ReturnsAsync([201008L, 200877L]);
        using var db = CreateDb();
        var access = new OrderAccess(User(null, agentId), customers.Object);
        var scope = await access.ScopeAsync(managed: true, Ct);
        return (scope, access.Apply(db.LegacyOrders, scope).ToQueryString());
    }

    [Fact]
    public async Task Nhan_vien_Viet_An_thay_don_cua_khach_minh_phu_trach_khong_chi_khach_dang_chon()
    {
        var (scope, sql) = await ManagedSqlAsync(55, viewAll: false);
        Assert.True(scope.IsManaged);
        Assert.Equal([201008L, 200877L], scope.CustomerIds);
        Assert.Contains("[CustomerID]", sql);
        Assert.Contains("200877", sql.Replace("@ids", "200877")); // danh sách khách đi vào câu lệnh (tham số / OPENJSON)
        Assert.DoesNotContain("[Customer_Staff_ID] =", sql);
    }

    [Fact]
    public async Task Nhan_vien_xem_moi_khach_thay_moi_don()
    {
        var (scope, _) = await ManagedSqlAsync(55, viewAll: true);
        Assert.True(scope.AllCustomers);
        Assert.Null(scope.CustomerIds);
    }

    [Fact]
    public async Task Khach_goi_trang_don_khach_phu_trach_khong_thay_don_nao()
    {
        var (scope, _) = await ManagedSqlAsync(null, viewAll: true);
        Assert.False(scope.IsManaged);
        Assert.Equal(-1, scope.CustomerId);
    }

    [Fact]
    public async Task Dong_don_kem_ma_va_ten_khach_khi_xem_nhieu_khach()
    {
        var customers = new Mock<ICustomersApi>();
        customers.Setup(c => c.GetByIdsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new CustomerSummary(201008, "KH01", "Công ty A", null, null, null, null, null)]);
        var access = new OrderAccess(User(null, 55), customers.Object);
        var dto = new OrderDto("1", 1, "1", "", null, "", "", "", "", "", null, "PACK", "wait", "", "", null, 0, null);
        var rows = await access.WithCustomersAsync(new OrderScope(-1, null, [201008L, 200877L]),
            [(new LegacyOrder { CustomerId = 201008 }, dto), (new LegacyOrder { CustomerId = 200877, CustomerName = "Tên trên đơn" }, dto)], Ct);

        Assert.Equal(new OrderCustomerDto("201008", "KH01", "Công ty A"), rows[0].Customer);
        Assert.Equal(new OrderCustomerDto("200877", "", "Tên trên đơn"), rows[1].Customer);
        // Phạm vi 1 khách ("Đơn hàng của tôi") → không gắn.
        Assert.Null((await access.WithCustomersAsync(new OrderScope(201008, null), [(new LegacyOrder { CustomerId = 201008 }, dto)], Ct))[0].Customer);
    }
}
