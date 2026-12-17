using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OpenApi;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// Đơn tạo qua API của môi trường đang xem, mới nhất trước, 20 đơn / trang. Đơn thật: trong 6 tháng (như khách trên portal),
/// người nhận / dịch vụ đọc MaVanDon. Lọc trạng thái — thật: draft · issued · cancel_requested · cancelled;
/// Sandbox: theo hành trình giả lập (CREATED … CANCELLED) hoặc cancel_requested.
/// </summary>
internal sealed record ListDevShipmentsQuery(
    int ClientId, int CustomerId, bool IsTest, string? Search, string? Status, DateOnly? From, DateOnly? To, int Page) : IRequest<DevPage<DevShipmentRow>>;

internal sealed class ListDevShipmentsHandler(OpenApiDbContext odb, ShipmentsDbContext db, TimeProvider clock)
    : IRequestHandler<ListDevShipmentsQuery, DevPage<DevShipmentRow>>
{
    public const int PageSize = 20;

    public Task<DevPage<DevShipmentRow>> Handle(ListDevShipmentsQuery q, CancellationToken ct) =>
        q.IsTest ? SandboxAsync(q, ct) : LiveAsync(q, ct);

    private (DateTime? From, DateTime? To) Range(ListDevShipmentsQuery q)
    {
        static DateTime Utc(DateOnly d) => new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
        return (q.From is { } f ? Utc(f) : null, q.To is { } t ? Utc(t.AddDays(1)) : null);
    }

    private async Task<DevPage<DevShipmentRow>> LiveAsync(ListDevShipmentsQuery q, CancellationToken ct)
    {
        var historyStart = new DateTimeOffset(OrderAccess.CustomerHistoryStart(VietnamTime.ToVietnam(clock.GetUtcNow()).Date), TimeSpan.FromHours(7)).UtcDateTime;
        var rows = odb.Shipments.AsNoTracking().Where(s => s.ClientId == q.ClientId && s.Status != ApiShipment.Pending && s.CreatedAt >= historyStart);
        var (from, to) = Range(q);
        if (from is { } f) rows = rows.Where(s => s.CreatedAt >= f);
        if (to is { } t) rows = rows.Where(s => s.CreatedAt < t);
        if (q.Search?.Trim() is { Length: > 0 } text) rows = rows.Where(s => s.Reference.Contains(text) || s.Bills.Any(b => b.BillCode == text));
        rows = q.Status switch
        {
            "draft" => rows.Where(s => s.Status == ApiShipment.Draft),
            "issued" => rows.Where(s => s.Status == ApiShipment.Issued && s.CancelStatus != OpenApiShipmentStore.CancelPending),
            "cancel_requested" => rows.Where(s => s.CancelStatus == OpenApiShipmentStore.CancelPending && s.Status != ApiShipment.Cancelled),
            "cancelled" => rows.Where(s => s.Status == ApiShipment.Cancelled),
            _ => rows
        };
        var total = await rows.CountAsync(ct);
        var page = await rows.OrderByDescending(s => s.Id).Skip((Page(q) - 1) * PageSize).Take(PageSize).Include(s => s.Bills).ToListAsync(ct);

        var ids = page.Where(s => s.MaVanDonId is not null).Select(s => (long)s.MaVanDonId!.Value).ToList();
        var orders = await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => ids.Contains(o.Id) && o.CustomerId == q.CustomerId).ToDictionaryAsync(o => o.Id, ct);
        var items = page.Select(s =>
        {
            var order = s.MaVanDonId is { } id ? orders.GetValueOrDefault((long)id) : null;
            var status = order is null ? (s.Status == ApiShipment.Draft ? "DRAFT" : "CANCELLED") : OpenApiShipmentStore.TrackingStatus(s, order);
            return new DevShipmentRow(s.Id, s.Reference, s.Bills.OrderBy(b => b.PackageNo).Select(b => b.BillCode).FirstOrDefault(),
                order?.ConsigneeName?.Trim(), order?.ConsigneeCountry?.Trim(), order?.ServiceName?.Trim(), status, CancelText(s.CancelStatus), s.CreatedAt);
        }).ToList();
        return new DevPage<DevShipmentRow>(items, total, Page(q), PageSize);
    }

    private async Task<DevPage<DevShipmentRow>> SandboxAsync(ListDevShipmentsQuery q, CancellationToken ct)
    {
        var rows = odb.SandboxShipments.AsNoTracking().Where(s => s.ClientId == q.ClientId);
        var (from, to) = Range(q);
        if (from is { } f) rows = rows.Where(s => s.CreatedAt >= f);
        if (to is { } t) rows = rows.Where(s => s.CreatedAt < t);
        if (q.Search?.Trim() is { Length: > 0 } text) rows = rows.Where(s => s.Reference.Contains(text) || s.BillCode == text);
        var tracking = Array.IndexOf(OpenApiShipmentStore.SandboxTracking, q.Status?.ToUpperInvariant());
        if (q.Status == "cancel_requested") rows = rows.Where(s => s.CancelStatus == OpenApiShipmentStore.CancelPending && s.TrackingStatus != 6);
        else if (tracking > 0) rows = rows.Where(s => s.TrackingStatus == tracking);
        var total = await rows.CountAsync(ct);
        var page = await rows.OrderByDescending(s => s.Id).Skip((Page(q) - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        var items = page.Select(s =>
        {
            var body = OpenApiShipmentStore.Decompress(s.Payload);
            var receiver = body?.Receiver;
            return new DevShipmentRow(s.Id, s.Reference, s.BillCode, receiver?.Contact ?? receiver?.Company, receiver?.CountryCode,
                body?.Service is { } sv ? $"{sv.Carrier}|{sv.Hub}" : null,
                OpenApiShipmentStore.SandboxTracking.ElementAtOrDefault(s.TrackingStatus) ?? "CREATED", CancelText(s.CancelStatus), s.CreatedAt);
        }).ToList();
        return new DevPage<DevShipmentRow>(items, total, Page(q), PageSize);
    }

    private static int Page(ListDevShipmentsQuery q) => Math.Clamp(q.Page, 1, 10_000);

    private static string? CancelText(byte? status) => status switch
    {
        OpenApiShipmentStore.CancelPending => "PENDING",
        OpenApiShipmentStore.CancelRejected => "REJECTED",
        OpenApiShipmentStore.CancelApproved => "APPROVED",
        _ => null
    };
}
