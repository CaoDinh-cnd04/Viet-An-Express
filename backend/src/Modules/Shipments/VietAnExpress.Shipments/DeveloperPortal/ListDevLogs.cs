using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// Nhật ký gọi API của môi trường đang xem (ApiRequestLog, lưu 180 ngày), mới nhất trước, 50 dòng / trang.
/// Kèm đăng nhập / xem secret trên trang dev. Tìm theo mã request (đầy đủ) hoặc Id đơn.
/// </summary>
internal sealed record ListDevLogsQuery(int ClientId, bool IsTest, bool ErrorsOnly, DateOnly? Date, string? Search, int Page) : IRequest<DevPage<DevLogRow>>;

internal sealed class ListDevLogsHandler(OpenApiDbContext db) : IRequestHandler<ListDevLogsQuery, DevPage<DevLogRow>>
{
    public const int PageSize = 50;

    /// <summary>Tên hiển thị theo ApiEndpoint.Id (OpenApiEndpoints).</summary>
    private static readonly Dictionary<byte, string> Endpoints = new()
    {
        [0] = "—", [1] = "GET /ping", [2] = "GET /services", [3] = "GET /countries", [4] = "GET /postal",
        [5] = "POST /shipments", [6] = "POST /shipments/batch", [7] = "GET /shipments", [8] = "POST /labels", [9] = "GET /labels/view",
        [10] = "GET /tracking", [11] = "POST /tracking/batch", [12] = "POST /shipments/{bill}/cancel", [13] = "POST /shipments/draft/{id}/cancel",
        [14] = "POST /sandbox/.../events", [OpenApiEndpoints.DevLogin] = "Đăng nhập trang dev", [OpenApiEndpoints.DevSecretView] = "Xem secret (trang dev)"
    };

    private static readonly Dictionary<byte, string> Results = typeof(OpenApiResult)
        .GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => f.GetValue(null)).OfType<OpenApiResult>()
        .ToDictionary(r => r.Id, r => r.Code);

    public async Task<DevPage<DevLogRow>> Handle(ListDevLogsQuery q, CancellationToken ct)
    {
        // Đăng nhập trang dev ghi IsTest = 0 nhưng hiện ở cả 2 môi trường.
        var rows = db.RequestLogs.AsNoTracking()
            .Where(l => l.ClientId == q.ClientId && (l.IsTest == q.IsTest || l.EndpointId == OpenApiEndpoints.DevLogin));
        if (q.ErrorsOnly) rows = rows.Where(l => l.HttpStatus >= 400);
        if (q.Date is { } d)
        {
            var from = new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
            var to = from.AddDays(1);
            rows = rows.Where(l => l.At >= from && l.At < to);
        }
        if (q.Search?.Trim() is { Length: > 0 } text)
            rows = Guid.TryParse(text, out var id) ? rows.Where(l => l.RequestId == id)
                : int.TryParse(text, out var shipment) ? rows.Where(l => l.ShipmentId == shipment)
                : rows.Where(l => false);

        var page = Math.Clamp(q.Page, 1, 10_000);
        var total = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(l => l.Id).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(l => new { l.At, l.EndpointId, l.HttpStatus, l.ResultCodeId, l.DurationMs, l.ErrorDetail, l.RequestId, l.ShipmentId })
            .ToListAsync(ct);
        return new DevPage<DevLogRow>(
            [.. items.Select(l => new DevLogRow(l.At, Endpoints.GetValueOrDefault(l.EndpointId, "—"), l.HttpStatus,
                Results.GetValueOrDefault(l.ResultCodeId, "—"), l.DurationMs, l.ErrorDetail, l.RequestId.ToString(), l.ShipmentId))],
            total, page, PageSize);
    }
}
