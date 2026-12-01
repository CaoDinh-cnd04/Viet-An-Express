using Microsoft.EntityFrameworkCore;
using Moq;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.DeletedOrders;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Đơn đã xóa (12/11/2026): nhân viên Việt An xóa đơn chưa đi (Status 2), khôi phục về Status 1; khách không xóa được.</summary>
public class DeletedOrdersTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static ShipmentsDbContext Db() => new(new DbContextOptionsBuilder<ShipmentsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private sealed class MemoryLog : IDeletedOrderLog
    {
        public readonly Dictionary<long, DeletedOrderEntry> Entries = [];
        public DeletedOrderEntry? Get(long orderId) => Entries.GetValueOrDefault(orderId);
        public void Record(long orderId, DeletedOrderEntry entry) => Entries[orderId] = entry;
        public void Remove(long orderId) => Entries.Remove(orderId);
    }

    private static ICurrentUser User(int? agentId, long customerId = 42)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(x => x.CustomerId).Returns(customerId);
        user.SetupGet(x => x.VietAnUserId).Returns(agentId);
        user.SetupGet(x => x.UserName).Returns(agentId is null ? "khach" : "testcs");
        return user.Object;
    }

    private static IWarehouseOrders Warehouse(bool received)
    {
        var w = new Mock<IWarehouseOrders>();
        w.Setup(x => x.ReceivedAsync(It.IsAny<long>(), It.IsAny<CancellationToken>())).ReturnsAsync(received);
        return w.Object;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 12, 3, 30, 0, TimeSpan.Zero); // 10:30 giờ Việt Nam
    }

    private static readonly TimeProvider Clock = new FixedClock();

    private static DeleteOrderHandler Deleter(ShipmentsDbContext db, ICurrentUser user, MemoryLog log, bool received = false) =>
        new(db, new OrderAccess(user, Mock.Of<ICustomersApi>()), user, Warehouse(received), log, Clock);

    private static async Task<ShipmentsDbContext> SeedAsync()
    {
        var db = Db();
        db.LegacyOrders.Add(new LegacyOrder { Id = 1, CustomerId = 42, OrderNumber = 6900001, CreateDate = DateTime.Today, Status = LegacyOrder.IssuedStatus });
        db.LegacyOrders.Add(new LegacyOrder { Id = 2, CustomerId = 42, OrderNumber = 6900002, CreateDate = DateTime.Today, Status = LegacyOrder.IssuedStatus, SentDate = new DateTime(2026, 11, 10) });
        db.LegacyOrders.Add(new LegacyOrder { Id = 3, CustomerId = 42, OrderNumber = 6900003, CreateDate = DateTime.Today, Status = LegacyOrder.IssuedStatus, Pod = "12/11/2026 09:00 JOHN" });
        db.LegacyOrders.Add(new LegacyOrder { Id = 4, CustomerId = 99, OrderNumber = 6900004, CreateDate = DateTime.Today, Status = LegacyOrder.IssuedStatus });
        await db.SaveChangesAsync(Ct);
        return db;
    }

    [Fact]
    public async Task Nhan_vien_xoa_don_chua_di_thi_chuyen_status_2_an_khoi_danh_sach_va_ghi_ly_do()
    {
        await using var db = await SeedAsync();
        var log = new MemoryLog();
        var result = await Deleter(db, User(7), log).Handle(new DeleteOrderCommand("6900001", "  Tạo sai người nhận  "), Ct);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(1L, await db.LegacyOrders.Select(o => o.Id).ToListAsync(Ct)); // mọi danh sách khác bỏ qua
        var row = await db.LegacyOrders.IgnoreQueryFilters().SingleAsync(o => o.Id == 1, Ct);
        Assert.Equal((LegacyOrder.DeletedStatus, 7, new DateTime(2026, 11, 12)), (row.Status, row.ModifyUser, row.ModifyDate));
        Assert.Equal([1L], await OrderSource.Of(db, deleted: true).Select(o => o.Id).ToListAsync(Ct));
        Assert.Equal(new DeletedOrderEntry("Tạo sai người nhận", 7, "testcs", new DateTime(2026, 11, 12, 10, 30, 0)), log.Get(1));
    }

    [Fact]
    public async Task Khong_xoa_duoc_don_da_di_da_phat_da_vao_kho_don_khach_khac_hoac_khach_tu_xoa()
    {
        await using var db = await SeedAsync();
        var log = new MemoryLog();
        Assert.Equal(DeletedOrderErrors.AlreadySent, (await Deleter(db, User(7), log).Handle(new("6900002", "x"), Ct)).Error);
        Assert.Equal(DeletedOrderErrors.AlreadySent, (await Deleter(db, User(7), log).Handle(new("6900003", "x"), Ct)).Error);
        Assert.Equal(DeletedOrderErrors.InWarehouse, (await Deleter(db, User(7), log, received: true).Handle(new("6900001", "x"), Ct)).Error);
        Assert.Equal("ORDER_NOT_FOUND", (await Deleter(db, User(7), log).Handle(new("6900004", "x"), Ct)).Error.Code); // khách 99
        Assert.Equal(DeletedOrderErrors.StaffOnly, (await Deleter(db, User(null), log).Handle(new("6900001", "x"), Ct)).Error);
        Assert.Equal(DeletedOrderErrors.ReasonRequired, (await Deleter(db, User(7), log).Handle(new("6900001", "   "), Ct)).Error);
        Assert.Empty(log.Entries);
        Assert.Equal(4, await db.LegacyOrders.CountAsync(Ct));
    }

    [Fact]
    public async Task Khoi_phuc_ve_status_1_giu_so_bill_va_bo_ly_do()
    {
        await using var db = await SeedAsync();
        var log = new MemoryLog();
        var agent = User(7);
        Assert.True((await Deleter(db, agent, log).Handle(new("6900001", "sai"), Ct)).IsSuccess);

        var restorer = new RestoreOrderHandler(db, new OrderAccess(agent, Mock.Of<ICustomersApi>()), agent, log, Clock);
        Assert.Equal(DeletedOrderErrors.StaffOnly, (await new RestoreOrderHandler(db, new OrderAccess(User(null), Mock.Of<ICustomersApi>()), User(null), log, Clock)
            .Handle(new("6900001"), Ct)).Error);
        Assert.True((await restorer.Handle(new("6900001"), Ct)).IsSuccess);

        var row = await db.LegacyOrders.SingleAsync(o => o.Id == 1, Ct);
        Assert.Equal((LegacyOrder.IssuedStatus, 6900001L), (row.Status, row.OrderNumber!.Value));
        Assert.Null(log.Get(1));
        Assert.Equal("ORDER_NOT_FOUND", (await restorer.Handle(new("6900001"), Ct)).Error.Code); // không còn ở mục đã xóa
    }

    [Fact]
    public async Task Copy_don_doc_duoc_ca_don_da_xoa()
    {
        await using var db = await SeedAsync();
        Assert.True((await Deleter(db, User(7), new MemoryLog()).Handle(new("6900001", "sai"), Ct)).IsSuccess);
        var customer = User(null);
        Assert.True((await new CopyOrderHandler(db, new OrderAccess(customer, Mock.Of<ICustomersApi>())).Handle(new("6900001"), Ct)).IsSuccess);
    }

    [Fact]
    public void Mo_ta_lan_xoa_co_nhat_ky_hoac_chi_con_cot_cu()
    {
        var order = new LegacyOrder { Id = 1, ModifyUser = 7, ModifyDate = new DateTime(2026, 11, 12) };
        var names = new Dictionary<int, string> { [7] = "testcs" };
        Assert.Equal(new OrderDeletedDto("12/11/2026 10:30", "testcs", "sai"),
            DeletedOrderInfo.Describe(order, new DeletedOrderEntry("sai", 7, "testcs", new DateTime(2026, 11, 12, 10, 30, 0)), names));
        Assert.Equal(new OrderDeletedDto("12/11/2026", "testcs", null), DeletedOrderInfo.Describe(order, null, names));
    }

    [Fact]
    public void Ly_do_bat_buoc_va_toi_da_500_ky_tu()
    {
        Assert.Equal("Sai", DeletedOrderRules.Reason(" Sai ").Value);
        Assert.Equal(DeletedOrderErrors.ReasonTooLong, DeletedOrderRules.Reason(new string('a', 501)).Error);
        Assert.True(DeletedOrderRules.IsWaiting(new LegacyOrder()));
        Assert.False(DeletedOrderRules.IsWaiting(new LegacyOrder { SentDate = DateTime.Today }));
    }
}
