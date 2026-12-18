using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.DeletedOrders;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Body hủy đơn (6.10).</summary>
internal sealed record OpenApiCancelRequest(string? Reason);

/// <summary>
/// POST /open/v1/shipments/{billCode}/cancel — đơn đã cấp bill, chưa đi (chưa ngày gửi / POD, kho chưa nhận): hủy ngay → CANCELLED
/// (18/12/2026; trước tạo yêu cầu hủy gửi CS). Đơn đã đi: báo lỗi, khách liên hệ CS. Hủy 1 bill = hủy cả đơn.
/// Yêu cầu hủy cũ còn chờ CS (CancelPending) vẫn theo luồng cũ.
/// </summary>
internal sealed record CancelOpenApiShipmentCommand(OpenApiKey Key, string BillCode, OpenApiCancelRequest Body) : IRequest<OpenApiOutcome>;

internal sealed class CancelOpenApiShipmentHandler(
    OpenApiDbContext odb, ShipmentsDbContext db, IOrderCancelRequests cancels, IWarehouseOrders warehouse, IDeletedOrderLog log, TimeProvider clock)
    : IRequestHandler<CancelOpenApiShipmentCommand, OpenApiOutcome>
{
    private static readonly OpenApiOutcome Missing = OpenApiOutcome.Fail(OpenApiResult.NotFound, "Không có bill này trong tài khoản");

    public async Task<OpenApiOutcome> Handle(CancelOpenApiShipmentCommand cmd, CancellationToken ct)
    {
        if (OpenApiCancelRules.Reason(cmd.Body.Reason) is { } invalid) return invalid;
        var bill = cmd.BillCode.Trim();
        if (cmd.Key.IsTest) return await SandboxAsync(cmd.Key, bill, cmd.Body.Reason!.Trim(), ct);

        var row = await odb.Shipments.Include(s => s.Bills)
            .FirstOrDefaultAsync(s => s.ClientId == cmd.Key.ClientId && s.Bills.Any(b => b.BillCode == bill), ct);
        if (row is null) return Missing;
        var ids = row.Bills.Select(b => (long)b.MaVanDonId).ToList();
        var orders = await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => ids.Contains(o.Id) && o.CustomerId == cmd.Key.CustomerId).ToListAsync(ct);
        await OpenApiShipmentStore.SyncAsync(odb, db, cancels, row, orders.FirstOrDefault(o => o.Id == row.MaVanDonId), cmd.Key.CustomerId,
            clock.GetUtcNow().UtcDateTime, ct);
        if (row.Status == ApiShipment.Cancelled) return OpenApiCancelRules.AlreadyCancelled;
        if (row.CancelStatus == OpenApiShipmentStore.CancelPending) return OpenApiCancelRules.Pending;

        // Chỉ đơn chưa đi: chưa có ngày gửi / POD (như xóa đơn ở portal) và kho chưa nhận vào dbo.Orders.
        foreach (var order in orders)
        {
            if (!DeletedOrderRules.IsWaiting(order) || (order.OrderNumber is { } number && await warehouse.ReceivedAsync(number, ct)))
                return OpenApiOutcome.Fail(OpenApiResult.AlreadyShipped, "Việt An đã nhận hàng / đơn đang đi — không hủy được qua API, liên hệ CS");
        }

        // Chưa đi → hủy ngay như nhân viên xóa đơn (18/12/2026): MaVanDon.Status 2, lý do vào nhật ký "Đơn đã xóa"; không qua CS.
        var bills = row.Bills.OrderBy(b => b.PackageNo).Select(b => b.BillCode).ToList();
        var reason = cmd.Body.Reason!.Trim();
        var nowVn = VietnamTime.Now(clock);
        await db.LegacyOrders.IgnoreQueryFilters()
            .Where(o => ids.Contains(o.Id) && o.CustomerId == cmd.Key.CustomerId && o.Status != LegacyOrder.DeletedStatus)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, LegacyOrder.DeletedStatus).SetProperty(o => o.ModifyDate, nowVn.Date), ct);
        foreach (var order in orders) log.Record(order.Id, new DeletedOrderEntry(reason, 0, "Open API", nowVn));
        row.Status = ApiShipment.Cancelled;
        row.CancelledAt = clock.GetUtcNow().UtcDateTime;
        await odb.SaveChangesAsync(ct);
        return OpenApiOutcome.Ok(new { id = row.Id, billCodes = bills, result = "CANCELLED" }, shipmentId: row.Id);
    }

    private async Task<OpenApiOutcome> SandboxAsync(OpenApiKey key, string bill, string reason, CancellationToken ct)
    {
        var row = await odb.SandboxShipments.FirstOrDefaultAsync(s => s.ClientId == key.ClientId && s.BillCode == bill.Split('-', 2)[0], ct);
        if (row is null || row.Status == ApiShipment.Draft) return Missing;
        if (row.Status == ApiShipment.Cancelled) return OpenApiCancelRules.AlreadyCancelled;
        if (row.CancelStatus == OpenApiShipmentStore.CancelPending) return OpenApiCancelRules.Pending;
        if (row.TrackingStatus is >= 2 and <= 4)
            return OpenApiOutcome.Fail(OpenApiResult.AlreadyShipped, "Việt An đã nhận hàng / đơn đang đi — không hủy được qua API, liên hệ CS");
        var now = clock.GetUtcNow().UtcDateTime;
        row.Status = ApiShipment.Cancelled;
        row.TrackingStatus = 6;
        row.UpdatedAt = now;
        SandboxEvents.Write(row, [.. SandboxEvents.Read(row), new SandboxEvent(now, "CANCELLED", reason, null)]);
        await odb.SaveChangesAsync(ct);
        var perPackage = OpenApiShipmentStore.Decompress(row.Payload) is { Service: { } s } && Drafts.PackageBills.Applies($"{s.Carrier}|{s.Hub}");
        return OpenApiOutcome.Ok(new { id = row.Id, billCodes = OpenApiShipmentStore.SandboxBills(row, perPackage), result = "CANCELLED" });
    }
}

internal static class OpenApiCancelRules
{
    public static readonly OpenApiOutcome AlreadyCancelled = OpenApiOutcome.Fail(OpenApiResult.AlreadyCancelled, "Đơn đã hủy");
    public static readonly OpenApiOutcome Pending = OpenApiOutcome.Fail(OpenApiResult.CancelPending, "Đơn đã có yêu cầu hủy đang chờ CS");

    public static OpenApiOutcome? Reason(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? OpenApiOutcome.Invalid([new("reason", "REQUIRED", "Bắt buộc")])
        : reason.Trim().Length > 500 ? OpenApiOutcome.Invalid([new("reason", "TOO_LONG", "Tối đa 500 ký tự")])
        : null;
}
