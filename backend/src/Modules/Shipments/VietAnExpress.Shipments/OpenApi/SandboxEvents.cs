using System.IO.Compression;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>1 sự kiện giả lập của đơn khóa thử (lưu ApiSandboxShipment.Events, JSON nén GZip).</summary>
internal sealed record SandboxEvent(DateTime At, string Status, string? Description, string? Location);

internal static class SandboxEvents
{
    public static IReadOnlyList<SandboxEvent> Read(ApiSandboxShipment row)
    {
        if (row.Events is not { Length: > 0 } bytes) return [];
        using var gzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<List<SandboxEvent>>(gzip, OpenApiJson.Options) ?? [];
    }

    public static void Write(ApiSandboxShipment row, IReadOnlyList<SandboxEvent> events)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal))
            JsonSerializer.Serialize(gzip, events, OpenApiJson.Options);
        row.Events = output.ToArray();
    }

    /// <summary>Giờ Việt Nam của yêu cầu hủy gần nhất (cancelRequest.requestedAt).</summary>
    public static DateTime? RequestedAtVn(ApiSandboxShipment row) =>
        Read(row).LastOrDefault(e => e.Status == "CANCEL_REQUESTED") is { } e
            ? VietAnExpress.SharedKernel.Application.VietnamTime.ToVietnam(new DateTimeOffset(DateTime.SpecifyKind(e.At, DateTimeKind.Utc))).DateTime
            : null;

    /// <summary>Lý do giả lập CS từ chối hủy (sự kiện CANCEL_REJECTED gần nhất).</summary>
    public static string? RejectNote(ApiSandboxShipment row) =>
        row.CancelStatus == OpenApiShipmentStore.CancelRejected ? Read(row).LastOrDefault(e => e.Status == "CANCEL_REJECTED")?.Description : null;
}

/// <summary>Body POST /open/v1/sandbox/shipments/{billCode}/events (OPEN_API.md 6.11).</summary>
internal sealed record SandboxEventRequest(string? Status, string? Description, string? Location);

/// <summary>Đổi trạng thái đơn khóa thử để khách kiểm thử luồng tra hành trình / hủy đơn. Khóa thật → 404.</summary>
internal sealed record AddSandboxEventCommand(OpenApiKey Key, string BillCode, SandboxEventRequest Body) : IRequest<OpenApiOutcome>;

internal sealed class AddSandboxEventHandler(OpenApiDbContext odb, TimeProvider clock) : IRequestHandler<AddSandboxEventCommand, OpenApiOutcome>
{
    private static readonly Dictionary<string, byte> Tracking = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RECEIVED"] = 2, ["IN_TRANSIT"] = 3, ["DELIVERED"] = 4, ["CANCELLED"] = 6, ["CANCEL_REJECTED"] = 1
    };

    public async Task<OpenApiOutcome> Handle(AddSandboxEventCommand cmd, CancellationToken ct)
    {
        if (!cmd.Key.IsTest) return OpenApiOutcome.Fail(OpenApiResult.NotFound, "Chỉ dùng với khóa thử");
        var status = cmd.Body.Status?.Trim().ToUpperInvariant() ?? "";
        if (!Tracking.TryGetValue(status, out var tracking))
            return OpenApiOutcome.Invalid([new("status", "INVALID_VALUE", string.Join(" | ", Tracking.Keys))]);
        if ((cmd.Body.Description?.Length ?? 0) > 500 || (cmd.Body.Location?.Length ?? 0) > 100)
            return OpenApiOutcome.Invalid([new("description", "TOO_LONG", "description ≤ 500, location ≤ 100 ký tự")]);

        var bill = cmd.BillCode.Trim().Split('-', 2)[0];
        var row = await odb.SandboxShipments.FirstOrDefaultAsync(s => s.ClientId == cmd.Key.ClientId && s.BillCode == bill, ct);
        if (row is null || row.Status == ApiShipment.Draft) return OpenApiOutcome.Fail(OpenApiResult.NotFound, "Không có bill thử này");
        if (row.Status == ApiShipment.Cancelled) return OpenApiOutcome.Fail(OpenApiResult.AlreadyCancelled, "Đơn thử đã hủy");
        if (status == "CANCEL_REJECTED" && row.CancelStatus != OpenApiShipmentStore.CancelPending)
            return OpenApiOutcome.Fail(OpenApiResult.ValidationError, "Đơn chưa có yêu cầu hủy đang chờ",
                new OpenApiFieldError("status", "INVALID_VALUE", "Gửi yêu cầu hủy (POST /shipments/{billCode}/cancel) trước"));

        switch (status)
        {
            case "CANCELLED":
                row.Status = ApiShipment.Cancelled;
                if (row.CancelStatus == OpenApiShipmentStore.CancelPending) row.CancelStatus = OpenApiShipmentStore.CancelApproved;
                break;
            case "CANCEL_REJECTED":
                row.CancelStatus = OpenApiShipmentStore.CancelRejected;
                break;
            default:
                // Đã nhận hàng / đang đi: yêu cầu hủy đang chờ coi như bị từ chối (hàng đã đi).
                if (row.CancelStatus == OpenApiShipmentStore.CancelPending) row.CancelStatus = OpenApiShipmentStore.CancelRejected;
                break;
        }
        row.TrackingStatus = tracking;
        var now = clock.GetUtcNow().UtcDateTime;
        row.UpdatedAt = now;
        SandboxEvents.Write(row, [.. SandboxEvents.Read(row), new SandboxEvent(now, status, cmd.Body.Description?.Trim(), cmd.Body.Location?.Trim())]);
        await odb.SaveChangesAsync(ct);
        return OpenApiOutcome.Ok(new { billCode = row.BillCode, trackingStatus = OpenApiShipmentStore.SandboxTracking[row.TrackingStatus] });
    }
}
