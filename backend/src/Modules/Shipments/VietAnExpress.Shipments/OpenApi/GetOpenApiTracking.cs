using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;
using VietAnExpress.Shipments.Tracking;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// GET /open/v1/tracking/{billCode} · POST /open/v1/tracking/batch (OPEN_API.md 6.9). Hành trình lấy đúng như trang "Đơn hàng của tôi"
/// (<see cref="GetOrderEventsQuery"/>: Order_Tracking + HUB-EZ / DHL / SPX); chỉ bill tạo qua API của chính tài khoản.
/// Kết quả theo thứ tự gửi, bill trùng chỉ trả 1 lần.
/// </summary>
internal sealed record GetOpenApiTrackingQuery(OpenApiKey Key, IReadOnlyList<string> Bills) : IRequest<IReadOnlyList<(string Bill, OpenApiOutcome Outcome)>>;

internal sealed class GetOpenApiTrackingHandler(
    OpenApiDbContext odb, ShipmentsDbContext db, ISender sender, IOrderTracking tracking, IOrderCancelRequests cancels, TimeProvider clock)
    : IRequestHandler<GetOpenApiTrackingQuery, IReadOnlyList<(string Bill, OpenApiOutcome Outcome)>>
{
    public const int MaxBills = 50;
    private static readonly OpenApiOutcome Missing = OpenApiOutcome.Fail(OpenApiResult.NotFound, "Không có bill này trong tài khoản");
    private static readonly string[] TimeFormats = ["dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy", "d/M/yyyy H:mm", "d/M/yyyy"];

    public async Task<IReadOnlyList<(string Bill, OpenApiOutcome Outcome)>> Handle(GetOpenApiTrackingQuery q, CancellationToken ct)
    {
        var bills = q.Bills.Select(b => b.Trim()).Where(b => b.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var results = new List<(string, OpenApiOutcome)>(bills.Count);
        if (q.Key.IsTest)
        {
            foreach (var bill in bills) results.Add((bill, await SandboxAsync(q.Key, bill, ct)));
            return results;
        }

        var rows = await odb.Shipments.Include(s => s.Bills)
            .Where(s => s.ClientId == q.Key.ClientId && s.Bills.Any(b => bills.Contains(b.BillCode))).ToListAsync(ct);
        var tracks = await tracking.FindAsync(bills, ct);
        foreach (var bill in bills)
        {
            var row = rows.FirstOrDefault(r => r.Bills.Any(b => b.BillCode == bill));
            var orderId = row?.Bills.First(b => b.BillCode == bill).MaVanDonId;
            var order = orderId is null ? null : await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && o.CustomerId == q.Key.CustomerId, ct);
            if (row is null || order is null || order.CreateDate < OrderAccess.CustomerHistoryStart(VietnamTime.ToVietnam(clock.GetUtcNow()).Date))
            {
                results.Add((bill, Missing));
                continue;
            }
            var main = row.MaVanDonId == order.Id ? order
                : await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(o => o.Id == row.MaVanDonId, ct);
            await OpenApiShipmentStore.SyncAsync(odb, db, cancels, row, main, q.Key.CustomerId, clock.GetUtcNow().UtcDateTime, ct);

            // Đơn đã hủy (Status 2) không còn trong danh sách đơn của khách → chỉ có các mốc của chính MaVanDon.
            IReadOnlyList<OrderEventDto> events = LegacyOrderView.Events(order, hideSigner: false);
            if (row.Status != ApiShipment.Cancelled && await sender.Send(new GetOrderEventsQuery(bill), ct) is { IsSuccess: true } found)
                events = found.Value;
            var status = OpenApiShipmentStore.TrackingStatus(row, order);
            var track = tracks.GetValueOrDefault(bill);
            var mapped = events.Select((e, i) => new
            {
                time = Time(e.Time),
                status = i == 0 && status == "DELIVERED" ? "DELIVERED" : e.Title == "Đã tạo vận đơn" ? "CREATED" : "IN_TRANSIT",
                description = e.Title,
                location = string.IsNullOrWhiteSpace(e.Location) ? null : e.Location
            }).ToList();
            results.Add((bill, OpenApiOutcome.Ok(new
            {
                billCode = bill,
                reference = row.Reference,
                trackingStatus = status,
                carrier = track?.CarrierName ?? (order.ServiceName ?? "").Split('|')[0],
                connectAwb = Text(track?.ConnectAwb) ?? Text(order.BillConnect),
                destination = Text(track?.Destination) ?? order.ConsigneeCountry,
                sentAt = order.SentDate is { } sent ? OpenApiShipmentStore.IsoVn(sent) : null,
                estimatedDelivery = (track?.EstimateDate ?? order.PodEstimate)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                delivered = status == "DELIVERED" ? new { time = mapped.FirstOrDefault()?.time, signer = (string?)null } : null,
                events = mapped
            }, shipmentId: row.Id)));
        }
        return results;
    }

    private async Task<OpenApiOutcome> SandboxAsync(OpenApiKey key, string bill, CancellationToken ct)
    {
        var row = await odb.SandboxShipments.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ClientId == key.ClientId && s.BillCode == bill.Split('-', 2)[0] && s.Status != ApiShipment.Draft, ct);
        if (row is null || OpenApiShipmentStore.Decompress(row.Payload) is not { } body) return Missing;
        var perPackage = Drafts.PackageBills.Applies($"{body.Service?.Carrier}|{body.Service?.Hub}");
        if (!OpenApiShipmentStore.SandboxBills(row, perPackage).Contains(bill, StringComparer.OrdinalIgnoreCase)) return Missing;
        var events = SandboxEvents.Read(row).Where(e => e.Status != "CANCEL_REJECTED" && e.Status != "CANCEL_REQUESTED")
            .Select(e => new { time = (string?)OpenApiShipmentStore.Iso(e.At), status = e.Status, description = e.Description, location = e.Location })
            .Reverse().ToList();
        events.Add(new { time = (string?)OpenApiShipmentStore.Iso(row.CreatedAt), status = "CREATED", description = (string?)"Đã tạo vận đơn", location = (string?)null });
        var status = OpenApiShipmentStore.SandboxTracking[row.TrackingStatus];
        var delivered = events.FirstOrDefault(e => e.status == "DELIVERED");
        return OpenApiOutcome.Ok(new
        {
            billCode = bill, reference = row.Reference, trackingStatus = status, carrier = body.Service?.Carrier, connectAwb = (string?)null,
            destination = body.Receiver?.CountryCode, sentAt = events.LastOrDefault(e => e.status is "IN_TRANSIT")?.time,
            estimatedDelivery = (string?)null, delivered = delivered is null ? null : new { delivered.time, signer = (string?)null }, events
        });
    }

    /// <summary>Giờ hành trình (giờ Việt Nam, "dd/MM/yyyy HH:mm") → ISO; không đọc được → null.</summary>
    private static string? Time(string value) =>
        DateTime.TryParseExact(value.Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? OpenApiShipmentStore.IsoVn(at) : null;

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
