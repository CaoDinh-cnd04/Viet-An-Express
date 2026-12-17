using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// POST /open/v1/shipments/draft/{id}/cancel — đơn chờ duyệt (DRAFT): hủy ngay = MaVanDon.Status 2 (giữ dòng, không xóa hẳn như nút Xóa nháp)
/// để khách tra lại thấy CANCELLED; nháp Status 2 không còn hiện ở "Đơn nháp &amp; chưa in" (<see cref="LegacyOrder.IsUnprinted"/>).
/// </summary>
internal sealed record CancelOpenApiDraftCommand(OpenApiKey Key, int Id, OpenApiCancelRequest Body) : IRequest<OpenApiOutcome>;

internal sealed class CancelOpenApiDraftHandler(OpenApiDbContext odb, ShipmentsDbContext db, IOrderCancelRequests cancels, TimeProvider clock)
    : IRequestHandler<CancelOpenApiDraftCommand, OpenApiOutcome>
{
    private static readonly OpenApiOutcome Missing = OpenApiOutcome.Fail(OpenApiResult.NotFound, "Không tìm thấy đơn");
    private static readonly OpenApiOutcome Issued = OpenApiOutcome.Fail(OpenApiResult.ValidationError,
        "Đơn đã được cấp bill — hủy bằng POST /shipments/{billCode}/cancel", new OpenApiFieldError("id", "INVALID_VALUE", "Đơn không còn ở trạng thái DRAFT"));

    public async Task<OpenApiOutcome> Handle(CancelOpenApiDraftCommand cmd, CancellationToken ct)
    {
        if (OpenApiCancelRules.Reason(cmd.Body.Reason) is { } invalid) return invalid;
        var now = clock.GetUtcNow().UtcDateTime;
        if (cmd.Key.IsTest)
        {
            var sandbox = await odb.SandboxShipments.FirstOrDefaultAsync(s => s.ClientId == cmd.Key.ClientId && s.Id == cmd.Id, ct);
            if (sandbox is null) return Missing;
            if (sandbox.Status == ApiShipment.Cancelled) return OpenApiCancelRules.AlreadyCancelled;
            if (sandbox.Status != ApiShipment.Draft) return Issued;
            sandbox.Status = ApiShipment.Cancelled;
            sandbox.TrackingStatus = 6;
            sandbox.UpdatedAt = now;
            await odb.SaveChangesAsync(ct);
            return OpenApiOutcome.Ok(new { id = sandbox.Id, billCodes = Array.Empty<string>(), result = "CANCELLED" });
        }

        var row = await odb.Shipments.Include(s => s.Bills)
            .FirstOrDefaultAsync(s => s.ClientId == cmd.Key.ClientId && s.Id == cmd.Id && s.Status != ApiShipment.Pending, ct);
        if (row?.MaVanDonId is not { } maVanDonId) return Missing;
        var order = await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == maVanDonId && o.CustomerId == cmd.Key.CustomerId, ct);
        await OpenApiShipmentStore.SyncAsync(odb, db, cancels, row, order, cmd.Key.CustomerId, now, ct);
        if (row.Status == ApiShipment.Cancelled) return OpenApiCancelRules.AlreadyCancelled;
        if (row.Status != ApiShipment.Draft) return Issued;

        // Chỉ đổi khi vẫn chưa có số bill: CS vừa in ở portal thì không hủy mất bill đã cấp.
        var today = VietnamTime.ToVietnam(clock.GetUtcNow()).Date;
        var changed = await db.LegacyOrders.IgnoreQueryFilters()
            .Where(o => o.Id == maVanDonId && o.OrderNumber == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, LegacyOrder.DeletedStatus).SetProperty(o => o.ModifyDate, today), ct);
        if (changed == 0) return Issued;
        row.Status = ApiShipment.Cancelled;
        row.CancelledAt = now;
        await odb.SaveChangesAsync(ct);
        return OpenApiOutcome.Ok(new { id = row.Id, billCodes = Array.Empty<string>(), result = "CANCELLED" }, shipmentId: row.Id);
    }
}
