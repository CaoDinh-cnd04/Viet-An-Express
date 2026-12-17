using System.Globalization;
using MediatR;
using VietAnExpress.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// GET /open/v1/shipments/{billCode} · ?id= · ?reference= (OPEN_API.md 6.7). Chỉ đơn tạo qua API của chính tài khoản, trong 6 tháng.
/// Đơn DRAFT mà CS đã cấp bill / xóa ở portal thì cập nhật trạng thái lúc xem.
/// </summary>
internal sealed record GetOpenApiShipmentQuery(OpenApiKey Key, string? BillCode, int? Id, string? Reference) : IRequest<OpenApiOutcome>;

internal sealed class GetOpenApiShipmentHandler(
    OpenApiDbContext odb, ShipmentsDbContext db, IOrderCancelRequests cancels, IOptions<CompanyInfo> company, TimeProvider clock)
    : IRequestHandler<GetOpenApiShipmentQuery, OpenApiOutcome>
{
    private static readonly OpenApiOutcome Missing = OpenApiOutcome.Fail(OpenApiResult.NotFound, "Không tìm thấy đơn");

    public async Task<OpenApiOutcome> Handle(GetOpenApiShipmentQuery q, CancellationToken ct) =>
        q.Key.IsTest ? await SandboxAsync(q, ct) : await LiveAsync(q, ct);

    private async Task<OpenApiOutcome> LiveAsync(GetOpenApiShipmentQuery q, CancellationToken ct)
    {
        var rows = odb.Shipments.Include(s => s.Bills).Where(s => s.ClientId == q.Key.ClientId && s.Status != ApiShipment.Pending);
        var bill = q.BillCode?.Trim();
        var row = q.Id is { } id ? await rows.FirstOrDefaultAsync(s => s.Id == id, ct)
            : !string.IsNullOrEmpty(bill) ? await rows.FirstOrDefaultAsync(s => s.Bills.Any(b => b.BillCode == bill), ct)
            : await rows.FirstOrDefaultAsync(s => s.Reference == q.Reference!.Trim(), ct);
        if (row?.MaVanDonId is not { } maVanDonId) return Missing;

        var order = await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == maVanDonId && o.CustomerId == q.Key.CustomerId, ct);
        if (order?.CreateDate < OrderAccess.CustomerHistoryStart(VietnamTime.ToVietnam(clock.GetUtcNow()).Date)) return Missing;
        var cancel = await OpenApiShipmentStore.SyncAsync(odb, db, cancels, row, order, q.Key.CustomerId, clock.GetUtcNow().UtcDateTime, ct);
        // Nháp bị xóa hẳn ở portal (nút Xóa ở Đơn nháp): không còn dữ liệu đơn, chỉ trả trạng thái CANCELLED.
        if (order is null)
            return OpenApiOutcome.Ok(new
            {
                id = row.Id, reference = row.Reference, status = "CANCELLED", billCode = (string?)null, billCodes = Array.Empty<string>(),
                trackingStatus = "CANCELLED", cancelledAt = row.CancelledAt is { } at ? OpenApiShipmentStore.Iso(at) : null
            }, shipmentId: row.Id);

        // Hub mỗi kiện 1 bill: gom kiện / dòng hàng của mọi bill lại thành 1 đơn như lúc tạo; dòng hàng ghi lại số kiện.
        var ids = row.Bills.Count > 0 ? row.Bills.OrderBy(b => b.PackageNo).Select(b => (long)b.MaVanDonId).ToList() : [maVanDonId];
        var (packageLines, itemLines) = await DraftStore.LinesAsync(db, ids, ct);
        var packages = ids.SelectMany(i => packageLines[(int)i]).ToList();
        var items = ids.Count > 1
            ? ids.SelectMany((i, index) => itemLines[(int)i].Select(it => { it.Package = index + 1; return it; })).ToList()
            : itemLines[(int)maVanDonId].ToList();
        var payload = OrderCopy.FromLegacy(order, packages, items);
        var (shipper, receiver, parts, invoice) = OpenApiShipmentRules.FromPayload(payload, null);
        var service = (order.ServiceName ?? "").Split('|', 2, StringSplitOptions.TrimEntries);
        var carrier = service[0];
        var hub = service.Length > 1 ? service[1] : "";
        var weights = OpenApiShipmentRules.Weights(parts, carrier, hub);
        var bills = row.Bills.OrderBy(b => b.PackageNo).Select(b => b.BillCode).ToList();
        var tracking = OpenApiShipmentStore.TrackingStatus(row, order);
        return OpenApiOutcome.Ok(new OpenApiShipmentDetailDto(
            row.Id, row.Reference, OpenApiShipmentStore.StatusText(row.Status), bills.FirstOrDefault(), bills, tracking,
            order.SentDate is { } sent ? OpenApiShipmentStore.IsoVn(sent) : null, null,
            row.CancelledAt is { } cancelled ? OpenApiShipmentStore.Iso(cancelled) : null, OpenApiShipmentStore.CancelRequest(row.CancelStatus, cancel),
            string.IsNullOrWhiteSpace(order.BillConnect) ? null : order.BillConnect.Trim(),
            parts.Sum(p => p.Quantity ?? 0), weights.Gross, weights.Chargeable,
            bills.Count > 0 ? $"{company.Value.PortalUrl.TrimEnd('/')}/tracking/{bills[0]}" : null,
            OpenApiShipmentStore.Iso(row.CreatedAt), new OpenApiServiceRef(carrier, hub),
            LegacyOrderView.IsDocument(order.GoodsName) ? "DOC" : "PACK",
            (LegacyOrderView.IsDocument(order.GoodsName) ? payload.Goods.DocContent : payload.Goods.Description) is { Length: > 0 } d ? d : order.GoodsName ?? "",
            shipper, receiver, parts, invoice), shipmentId: row.Id);
    }

    private async Task<OpenApiOutcome> SandboxAsync(GetOpenApiShipmentQuery q, CancellationToken ct)
    {
        var rows = odb.SandboxShipments.AsNoTracking().Where(s => s.ClientId == q.Key.ClientId);
        // Bill thử của hub mỗi kiện 1 bill có đuôi "-k" (T0000012-2) → tìm theo phần trước dấu "-".
        var bill = q.BillCode?.Trim().Split('-', 2)[0];
        var row = q.Id is { } id ? await rows.FirstOrDefaultAsync(s => s.Id == id, ct)
            : !string.IsNullOrEmpty(bill) ? await rows.FirstOrDefaultAsync(s => s.BillCode == bill, ct)
            : await rows.FirstOrDefaultAsync(s => s.Reference == q.Reference!.Trim(), ct);
        if (row is null || OpenApiShipmentStore.Decompress(row.Payload) is not { } body) return Missing;

        var carrier = body.Service?.Carrier ?? "";
        var hub = body.Service?.Hub ?? "";
        var perPackage = PackageBills.Applies($"{carrier}|{hub}");
        var bills = OpenApiShipmentStore.SandboxBills(row, perPackage);
        if (!string.IsNullOrEmpty(q.BillCode) && !bills.Contains(q.BillCode.Trim(), StringComparer.OrdinalIgnoreCase)) return Missing;
        var weights = OpenApiShipmentRules.Weights(body.Packages ?? [], carrier, hub);
        return OpenApiOutcome.Ok(new OpenApiShipmentDetailDto(
            row.Id, row.Reference, OpenApiShipmentStore.StatusText(row.Status), bills.FirstOrDefault(), bills,
            row.Status == ApiShipment.Draft ? "DRAFT" : OpenApiShipmentStore.SandboxTracking[row.TrackingStatus], null, null, null,
            OpenApiShipmentStore.CancelRequest(row.CancelStatus, null, $"TEST-{row.Id}", SandboxEvents.RequestedAtVn(row), SandboxEvents.RejectNote(row)), null,
            row.Pieces, weights.Gross, weights.Chargeable,
            bills.Count > 0 ? $"{company.Value.PortalUrl.TrimEnd('/')}/tracking/{bills[0]}" : null,
            OpenApiShipmentStore.Iso(row.CreatedAt), new OpenApiServiceRef(carrier, hub), body.ShipmentType?.ToUpperInvariant() ?? "",
            body.Description ?? "", body.Shipper ?? new OpenApiShipper(), body.Receiver ?? new OpenApiReceiver(), body.Packages ?? [], body.Invoice));
    }
}
