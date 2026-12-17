using Microsoft.EntityFrameworkCore;
using Moq;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Persistence;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

// In / xoá cùng 1 đơn nháp từ 2 request cùng lúc — chạy trên database tạm, không bao giờ trên database ứng dụng.
public class DraftConcurrencySqlServerTests(DraftSqlServerFixture fixture) : IClassFixture<DraftSqlServerFixture>
{
    public static bool SqlServerAvailable => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("VIETAN_TEST_SQLSERVER"));
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static OrderAccess Access(ICustomersApi? customers = null, int? agentId = null)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.CustomerId).Returns(DraftSqlServerFixture.CustomerId);
        user.SetupGet(u => u.VietAnUserId).Returns(agentId);
        return new OrderAccess(user.Object, customers ?? Mock.Of<ICustomersApi>());
    }

    private static PrintDraftHandler Print(ShipmentsDbContext db, ICustomersApi? customers = null, int? agentId = null)
    {
        var geo = new Mock<IGeoLookup>();
        geo.Setup(g => g.GetCountriesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var remote = new Mock<IRemoteAreaLookup>();
        remote.Setup(r => r.FindAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        return new PrintDraftHandler(db, Access(customers, agentId), Numbers(db), remote.Object, geo.Object, TimeProvider.System, customers ?? Mock.Of<ICustomersApi>());
    }

    private static LegacyOrderNumberAllocator Numbers(ShipmentsDbContext db) =>
        new(db, TimeProvider.System, Microsoft.Extensions.Logging.Abstractions.NullLogger<LegacyOrderNumberAllocator>.Instance);

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Khach_moi_in_bill_nguoi_gui_khac_thi_don_va_ho_so_sang_khach_moi_rieng()
    {
        const long other = 4300;
        var current = new CustomerSummary(DraftSqlServerFixture.CustomerId, "42", "Người khác", null, null, "0911111111", null, null, IsNew: true, ManagerId: 7);
        var customers = new Mock<ICustomersApi>();
        customers.Setup(c => c.GetByIdAsync(current.Id, It.IsAny<CancellationToken>())).ReturnsAsync(current);
        customers.Setup(c => c.SplitNewCustomerAsync(current, It.Is<NewCustomerInfo>(i => i.CompanyName == "Shop A" && i.Phone == "0900000000" && i.Address == "1 Sender St"), 7, It.IsAny<CancellationToken>())).ReturnsAsync(other);
        var id = await fixture.AddReadyDraftAsync();
        await using (var db = fixture.CreateDb())
            Assert.True((await Print(db, customers.Object, 7).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);

        await using var check = fixture.CreateDb();
        Assert.Equal(other, (await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).CustomerId);
        customers.Verify(c => c.FillNewCustomerAsync(other, It.Is<NewCustomerInfo>(i => i.CompanyName == "Shop A"), 7, It.IsAny<CancellationToken>()), Times.Once);
        customers.Verify(c => c.FillNewCustomerAsync(current.Id, It.IsAny<NewCustomerInfo>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        customers.Verify(c => c.AssignNewCustomerManagerAsync(other, 7, 7, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Nhap_luu_luc_khach_moi_ma_CS_da_hoan_thien_thanh_khach_khac_thi_van_tach_khach_moi()
    {
        const long other = 4301;
        var finished = new CustomerSummary(DraftSqlServerFixture.CustomerId, "NGUYENTHIB", "Nguyễn Thị B 091****111", null, null, "0911111111", null, null);
        var customers = new Mock<ICustomersApi>();
        customers.Setup(c => c.GetByIdAsync(finished.Id, It.IsAny<CancellationToken>())).ReturnsAsync(finished);
        customers.Setup(c => c.GetAccountManagerAsync(finished.Id, It.IsAny<CancellationToken>())).ReturnsAsync(new AccountManager(9, "sale", "Sale", null, null, null, true));
        customers.Setup(c => c.SplitNewCustomerAsync(It.Is<CustomerSummary>(s => s.IsNew && s.ManagerId == 9), It.IsAny<NewCustomerInfo>(), 7, It.IsAny<CancellationToken>())).ReturnsAsync(other);
        customers.Setup(c => c.FillNewCustomerAsync(other, It.IsAny<NewCustomerInfo>(), 7, It.IsAny<CancellationToken>())).ReturnsAsync("Shop A 090****000");
        var id = await fixture.AddReadyDraftAsync();
        await using (var db = fixture.CreateDb())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE dbo.MaVanDon SET CustomerName = SenderName, CreateUser = 7 WHERE ID = {id}", Ct);
            Assert.True((await Print(db, customers.Object, 7).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);
        }

        await using var check = fixture.CreateDb();
        var order = await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct);
        Assert.Equal(other, order.CustomerId);
        Assert.Equal("Shop A 090****000", order.CustomerName); // khớp tên hồ sơ — PM gán bill theo tên
        customers.Verify(c => c.AssignNewCustomerManagerAsync(other, 9, 7, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(false, "Shop A", "Shop A", 7, true)]
    [InlineData(true, "Shop A", "Shop A", 7, false)] // vẫn là khách mới
    [InlineData(false, "Nguyễn Thị B", "Nguyễn Thị B", 7, false)] // CS chỉ thêm đuôi SĐT vào tên
    [InlineData(false, "Công ty X", "Shop A", 7, false)] // đơn của khách đã có, gửi hộ người khác
    [InlineData(false, "Shop A", "Shop A", 0, false)] // khách tự tạo
    public void Nhan_ra_nhap_luu_luc_khach_con_la_khach_moi(bool isNew, string orderName, string sender, int createdBy, bool expected) =>
        Assert.Equal(expected, OrderAccess.DraftedAsNewCustomer(
            new CustomerSummary(1, "B", "Nguyễn Thị B 091****111", null, null, null, null, null, IsNew: isNew), orderName, sender, createdBy));

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task He_thong_cu_chen_trung_so_vua_in_thi_portal_cap_lai_so_khac()
    {
        var id = await fixture.AddReadyDraftAsync();
        long number;
        await using (var db = fixture.CreateDb())
        {
            Assert.True((await Print(db).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);
            number = (await db.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).OrderNumber!.Value;
        }

        // Phần mềm cũ (MAX + 1, đọc không khóa) đã đọc MAX trước khi portal ghi số → chèn đơn trùng số ngay sau khi portal commit.
        long legacyId;
        await using (var db = fixture.CreateDb())
        {
            var legacy = new LegacyOrder { CustomerId = 7, Status = LegacyOrder.IssuedStatus, OrderNumber = number, ConsigneeName = "Legacy" };
            db.LegacyOrders.Add(legacy);
            await db.SaveChangesAsync(Ct);
            legacyId = legacy.Id;
        }

        await using (var db = fixture.CreateDb())
        {
            var reissued = await Numbers(db).ReissueTakenAsync([id], Ct);
            Assert.True(reissued.ContainsKey(id));
        }

        await using var check = fixture.CreateDb();
        var portal = await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct);
        var old = await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == legacyId, Ct);
        Assert.Equal(number, old.OrderNumber); // đơn của hệ thống cũ giữ nguyên
        Assert.NotEqual(number, portal.OrderNumber);
        Assert.False(await check.LegacyOrders.AnyAsync(o => o.OrderNumber == portal.OrderNumber && o.Id != id, Ct));
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Tuyen_moi_kien_1_bill_in_don_2_kien_ra_2_van_don()
    {
        var id = await fixture.AddReadyDraftAsync();
        await using (var db = fixture.CreateDb())
        {
            await db.Drafts().Where(o => o.Id == id).ExecuteUpdateAsync(s => s.SetProperty(o => o.ServiceName, "Chuyên tuyến|UK").SetProperty(o => o.Pieces, 2), Ct);
            await db.LegacyPackageLines.Where(p => p.OrderId == (int)id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Quantity, 2), Ct);
            await db.LegacyInvoiceLines.Where(i => i.OrderId == (int)id).ExecuteUpdateAsync(s => s.SetProperty(i => i.Package, 1), Ct);
            db.LegacyInvoiceLines.Add(new LegacyInvoiceLine { OrderId = (int)id, DescriptionEn = "Shoes", DescriptionVi = "Giày", Quantity = 1, Unit = "PCS", UnitPrice = 20, Amount = 20, Package = 2 });
            await db.SaveChangesAsync(Ct);
        }

        IReadOnlyList<string> codes;
        await using (var db = fixture.CreateDb())
        {
            var result = await Print(db).Handle(new PrintDraftCommand(id), Ct);
            Assert.True(result.IsSuccess);
            codes = result.Value.BillCodes;
        }

        Assert.Equal(2, codes.Distinct().Count());
        await using var check = fixture.CreateDb();
        var numbers = codes.Select(long.Parse).ToList();
        var orders = await check.LegacyOrders.AsNoTracking().Where(o => numbers.Contains(o.OrderNumber!.Value)).OrderBy(o => o.OrderNumber).ToListAsync(Ct);
        Assert.Equal([10m, 20m], orders.Select(o => o.GoodsValue ?? 0));
        Assert.All(orders, o => Assert.Equal((1, 1.5m, "Receiver"), (o.Pieces, o.WeightKg, o.ConsigneeName)));
        var (packages, items) = await DraftStore.LinesAsync(check, [.. orders.Select(o => o.Id)], Ct);
        Assert.All(orders, o => Assert.Equal(1, Assert.Single(packages[(int)o.Id]).Quantity));
        Assert.Equal(["Clothes", "Shoes"], orders.Select(o => Assert.Single(items[(int)o.Id]).DescriptionEn));
    }

    private static async Task<long> CounterAsync(ShipmentsDbContext db) =>
        (await db.Database.SqlQuery<long>($"SELECT CAST(ConfigValue_Int AS bigint) AS [Value] FROM dbo.TConfig WHERE ConfigName = N'MaxOrderNumber'")
            .ToListAsync(Ct)).Single();

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task In_bill_lay_so_tu_bo_dem_TConfig_nhu_he_thong_cu()
    {
        // Hệ thống cũ (p_MVD_Print_Bill) cấp số = TConfig.MaxOrderNumber + 1 → portal dùng chung bộ đếm đó.
        var id = await fixture.AddReadyDraftAsync();
        await using var db = fixture.CreateDb();
        var before = await CounterAsync(db);
        Assert.True((await Print(db).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);

        Assert.Equal(before + 1, (await db.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).OrderNumber);
        Assert.Equal(before + 1, await CounterAsync(db)); // bộ đếm đã tăng — lần in sau của hệ thống cũ ra số kế tiếp
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Bo_dem_thap_hon_so_da_dung_thi_bo_qua_so_do()
    {
        // Portal trước 23/10/2026 cấp MAX + 1 không qua bộ đếm → bộ đếm có thể đưa ra số đã có đơn dùng.
        var id = await fixture.AddReadyDraftAsync();
        long before;
        await using (var db = fixture.CreateDb())
        {
            before = await CounterAsync(db);
            db.LegacyOrders.Add(new LegacyOrder { CustomerId = 7, Status = LegacyOrder.IssuedStatus, OrderNumber = before + 1, ConsigneeName = "Legacy" });
            await db.SaveChangesAsync(Ct);
            var lot = (before + 2).ToString(System.Globalization.CultureInfo.InvariantCulture);
            await db.Database.ExecuteSqlAsync($"INSERT dbo.Orders (OrderNumber, CustomerID) VALUES ({lot}, 188722), (N'XOART5462180', 1)", Ct);
            Assert.True((await Print(db).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);
        }

        await using var check = fixture.CreateDb();
        Assert.Equal(before + 3, (await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).OrderNumber);
        Assert.Equal(before + 3, await CounterAsync(check));
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Lo_hang_khach_khac_ghi_trung_so_ngay_sau_khi_in_thi_portal_cap_lai()
    {
        var id = await fixture.AddReadyDraftAsync();
        long number;
        await using (var db = fixture.CreateDb())
        {
            Assert.True((await Print(db).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);
            number = (await db.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).OrderNumber!.Value;
            var text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            // Lô cùng khách = nhân viên đang xử lý chính đơn portal → không coi là trùng; lô khách khác → trùng.
            await db.Database.ExecuteSqlAsync($"INSERT dbo.Orders (OrderNumber, CustomerID) VALUES ({text}, {(int)DraftSqlServerFixture.CustomerId})", Ct);
            Assert.Empty(await Numbers(db).ReissueTakenAsync([id], Ct));
            await db.Database.ExecuteSqlAsync($"INSERT dbo.Orders (OrderNumber, CustomerID) VALUES ({text}, 188722)", Ct);
            Assert.True((await Numbers(db).ReissueTakenAsync([id], Ct)).ContainsKey(id));
        }

        await using var check = fixture.CreateDb();
        Assert.NotEqual(number, (await check.LegacyOrders.AsNoTracking().SingleAsync(o => o.Id == id, Ct)).OrderNumber);
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Hai_nguoi_cung_in_1_nhap_chi_1_nguoi_duoc_cap_bill_nguoi_sau_bao_don_da_in()
    {
        var id = await fixture.AddReadyDraftAsync();
        await using var db1 = fixture.CreateDb();
        await using var db2 = fixture.CreateDb();

        var results = await Task.WhenAll(
            Print(db1).Handle(new PrintDraftCommand(id), Ct),
            Print(db2).Handle(new PrintDraftCommand(id), Ct));

        var ok = Assert.Single(results, r => r.IsSuccess);
        var failed = Assert.Single(results, r => r.IsFailure);
        // Người sau chờ khóa rồi thấy đơn đã in (DRAFT_CHANGED), hoặc tới sau khi người trước in xong — đơn không còn ở nháp (DRAFT_NOT_FOUND).
        Assert.Contains(failed.Error.Code, new[] { "DRAFT_CHANGED", "DRAFT_NOT_FOUND" });

        await using var check = fixture.CreateDb();
        var order = await check.LegacyOrders.IgnoreQueryFilters().AsNoTracking().SingleAsync(o => o.Id == id, Ct);
        Assert.Equal(LegacyOrder.IssuedStatus, order.Status);
        // Bill người được in nhận chính là bill lưu trong đơn — không bị lần in thứ 2 cấp số khác đè lên.
        Assert.Equal(ok.Value.BillCode, order.VaBill ?? order.OrderNumber?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.NotNull(order.OrderNumber);
    }

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Xoa_nhap_vua_duoc_in_bao_loi_khong_xoa_mat_van_don()
    {
        var id = await fixture.AddReadyDraftAsync();
        await using (var db = fixture.CreateDb())
            Assert.True((await Print(db).Handle(new PrintDraftCommand(id), Ct)).IsSuccess);

        // Người thứ 2 vẫn còn mở danh sách nháp cũ và bấm xoá.
        await using (var db = fixture.CreateDb())
        {
            var deleted = await new DeleteDraftHandler(db, Access()).Handle(new DeleteDraftCommand(id), Ct);
            Assert.True(deleted.IsFailure);
        }

        await using var check = fixture.CreateDb();
        Assert.True(await check.LegacyOrders.AnyAsync(o => o.Id == id, Ct));
    }
}

public class LegacyTriggerSqlServerTests(DraftSqlServerFixture fixture) : IClassFixture<DraftSqlServerFixture>
{
    public static bool SqlServerAvailable => DraftConcurrencySqlServerTests.SqlServerAvailable;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Ghi_don_kien_dong_hang_vao_bang_cu_co_trigger()
    {
        var id = await fixture.AddReadyDraftAsync(withLines: false);
        await using (var db = fixture.CreateDb())
        {
            db.LegacyPackageLines.Add(new LegacyPackageLine { OrderId = (int)id, Quantity = 1, PackType = "PACK", LengthCm = 10, WidthCm = 10, HeightCm = 10, WeightKg = 1.5m });
            db.LegacyInvoiceLines.Add(new LegacyInvoiceLine { OrderId = (int)id, DescriptionEn = "Clothes", Quantity = 1, UnitPrice = 5 });
            var order = await db.LegacyOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == id, Ct);
            order.ConsigneeName = "Receiver 2";
            await db.SaveChangesAsync(Ct);
        }

        await using var check = fixture.CreateDb();
        Assert.Equal(1, await check.LegacyPackageLines.CountAsync(p => p.OrderId == id, Ct));
        Assert.Equal(1, await check.LegacyInvoiceLines.CountAsync(i => i.OrderId == id, Ct));
        Assert.Equal("Receiver 2", (await check.LegacyOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == id, Ct)).ConsigneeName);
    }
}

public class AppLockSqlServerTests(DraftSqlServerFixture fixture) : IClassFixture<DraftSqlServerFixture>
{
    public static bool SqlServerAvailable => DraftConcurrencySqlServerTests.SqlServerAvailable;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact(Skip = "Set VIETAN_TEST_SQLSERVER to run disposable SQL Server integration tests", SkipUnless = nameof(SqlServerAvailable))]
    public async Task Kiem_tra_roi_ghi_trong_khoa_ung_dung_2_request_cung_luc_chi_ghi_1_lan()
    {
        // Mô phỏng tạo tài khoản con cùng tên: "chưa có thì thêm" chạy song song 5 lần → chỉ đúng 1 dòng.
        var key = "LOCK-" + Guid.NewGuid().ToString("N")[..8];
        async Task<bool> TryAdd()
        {
            await using var db = fixture.CreateDb();
            return await db.WithAppLockAsync("test:" + key, async () =>
            {
                if (await db.LegacyOrders.IgnoreQueryFilters().AnyAsync(o => o.CustomerBill == key, Ct)) return false;
                await Task.Delay(50, Ct); // nới khoảng giữa kiểm tra và ghi để lộ lỗi nếu không khóa
                db.LegacyOrders.Add(new LegacyOrder { CustomerId = DraftSqlServerFixture.CustomerId, CustomerBill = key, Status = LegacyOrder.DraftStatus });
                await db.SaveChangesAsync(Ct);
                return true;
            }, Ct);
        }

        var added = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => TryAdd()));

        Assert.Single(added, x => x);
        await using var check = fixture.CreateDb();
        Assert.Equal(1, await check.LegacyOrders.IgnoreQueryFilters().CountAsync(o => o.CustomerBill == key, Ct));
    }
}

public sealed class DraftSqlServerFixture : IAsyncLifetime
{
    public const long CustomerId = 42;
    private const string Prefix = "vietan_tests_drafts_";
    private readonly string databaseName = Prefix + Guid.NewGuid().ToString("N");
    private string? connectionString;

    internal ShipmentsDbContext CreateDb() => new(new DbContextOptionsBuilder<ShipmentsDbContext>()
        .UseSqlServer(connectionString ?? throw new InvalidOperationException("VIETAN_TEST_SQLSERVER is required"),
            sql => sql.EnableRetryOnFailure(3))
        .Options);

    /// <summary>1 đơn nháp đủ thông tin để in (Status = 0, chưa có số bill).</summary>
    internal async Task<long> AddReadyDraftAsync(bool withLines = true)
    {
        await using var db = CreateDb();
        var draft = new LegacyOrder
        {
            CustomerId = CustomerId, Status = LegacyOrder.DraftStatus, VaBill = "VAHCM",
            SenderName = "Shop A", SenderContactName = "Ms A", SenderPhone = "0900000000", SenderAddress = "1 Sender St",
            ConsigneeName = "Receiver", ConsigneeContactName = "Mr B", ConsigneePhone = "6590000000", ConsigneeCountry = "Singapore", ConsigneeCity = "Singapore",
            ConsigneeAddress1 = "1 Test Road", ConsigneeAddress2 = "Unit 2", ConsigneePostalCode = "123456", ServiceName = "DHL|Singapore",
            WeightKg = 1.5m, Pieces = 1, GoodsName = "Clothes", Currency = "USD", ExportReason = "Sale"
        };
        db.LegacyOrders.Add(draft);
        await db.SaveChangesAsync();
        if (!withLines) return draft.Id;
        // Từ 04/11/2026 in bill kiểm tra đủ kiện + dòng invoice (PrintReadiness).
        db.LegacyPackageLines.Add(new LegacyPackageLine { OrderId = (int)draft.Id, Quantity = 1, PackType = "CARTON", LengthCm = 10, WidthCm = 10, HeightCm = 10, WeightKg = 1.5m });
        db.LegacyInvoiceLines.Add(new LegacyInvoiceLine { OrderId = (int)draft.Id, DescriptionEn = "Clothes", DescriptionVi = "Quần áo", Quantity = 1, Unit = "PCS", UnitPrice = 10, Amount = 10 });
        await db.SaveChangesAsync();
        return draft.Id;
    }

    public async ValueTask InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("VIETAN_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server)) return;
        connectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(server) { InitialCatalog = databaseName }.ConnectionString;
        await using var schema = new TestSchemaDb(new DbContextOptionsBuilder<TestSchemaDb>().UseSqlServer(connectionString).Options);
        await schema.Database.EnsureCreatedAsync();
        // Bảng thật trên máy chủ có trigger của hệ thống cũ — SQL Server từ chối INSERT/UPDATE ... OUTPUT trên bảng có trigger.
        await schema.Database.ExecuteSqlRawAsync("CREATE TRIGGER [dbo].[TR_Test_MaVanDon] ON [dbo].[MaVanDon] AFTER INSERT, UPDATE, DELETE AS SET NOCOUNT ON;");
        await schema.Database.ExecuteSqlRawAsync("CREATE TRIGGER [dbo].[TR_Test_PCS_DIM] ON [dbo].[MaVanDon_PCS_DIM] AFTER INSERT, UPDATE, DELETE AS SET NOCOUNT ON;");
        await schema.Database.ExecuteSqlRawAsync("CREATE TRIGGER [dbo].[TR_Test_ChiTietHang] ON [dbo].[MaVanDon_ChiTietHang] AFTER INSERT, UPDATE, DELETE AS SET NOCOUNT ON;");
        // Bảng lô hàng của phần mềm cũ (dùng chung dãy số bill, OrderNumber kiểu chữ) — chỉ các cột portal đọc.
        await schema.Database.ExecuteSqlRawAsync("CREATE TABLE [dbo].[Orders] ([OrderID] int IDENTITY PRIMARY KEY, [OrderNumber] nvarchar(50) NULL, [CustomerID] int NULL);");
        await schema.Database.ExecuteSqlRawAsync("CREATE TABLE [dbo].[Countries] ([CountryID] int NOT NULL PRIMARY KEY, [CountryCode] nvarchar(50) NULL, [CountryName] nvarchar(250) NULL); INSERT [dbo].[Countries] VALUES (1, N'SG', N'Singapore');");
        // Bộ đếm số bill của hệ thống cũ (thủ tục p_MVD_Print_Bill tăng dòng này).
        await schema.Database.ExecuteSqlRawAsync("CREATE TABLE [dbo].[TConfig] ([ConfigName] nvarchar(100) NOT NULL PRIMARY KEY, [ConfigValue_Int] int NULL); INSERT [dbo].[TConfig] VALUES (N'MaxOrderNumber', 6180000);");
    }

    public async ValueTask DisposeAsync()
    {
        if (connectionString is null) return;
        // Chỉ xoá đúng database tạm do fixture này tạo.
        if (!databaseName.StartsWith(Prefix, StringComparison.Ordinal) || !Guid.TryParseExact(databaseName[Prefix.Length..], "N", out _))
            throw new InvalidOperationException("Invalid disposable database name");
        Microsoft.Data.SqlClient.SqlConnection.ClearAllPools();
        await using var schema = new TestSchemaDb(new DbContextOptionsBuilder<TestSchemaDb>().UseSqlServer(connectionString).Options);
        await schema.Database.EnsureDeletedAsync();
        connectionString = null;
    }

    // Chỉ trong database tạm: cho phép tạo 3 bảng vận đơn của hệ thống cũ.
    private sealed class TestSchemaDb(DbContextOptions<TestSchemaDb> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfiguration(new LegacyOrderConfiguration());
            modelBuilder.ApplyConfiguration(new LegacyPackageLineConfiguration());
            modelBuilder.ApplyConfiguration(new LegacyInvoiceLineConfiguration());
            modelBuilder.Entity<LegacyOrder>().ToTable("MaVanDon", "dbo", t => t.ExcludeFromMigrations(false));
            modelBuilder.Entity<LegacyPackageLine>().ToTable("MaVanDon_PCS_DIM", "dbo", t => t.ExcludeFromMigrations(false));
            modelBuilder.Entity<LegacyInvoiceLine>().ToTable("MaVanDon_ChiTietHang", "dbo", t => t.ExcludeFromMigrations(false));
        }
    }
}
