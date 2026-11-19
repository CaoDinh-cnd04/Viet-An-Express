using System.Text.Json.Nodes;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>Quy tắc tra DHL trực tiếp: bill nào cần hỏi, đọc kết quả DHL, ghép vào hành trình cũ. Hàm thuần — có test.</summary>
internal static class DhlRules
{
    /// <summary>
    /// Mã cần hỏi DHL của 1 bill, null = không hỏi. Như tác vụ cũ: hãng (dbo.Carriers) "DHL…" và Orders.ConnectAWB bắt đầu bằng chữ số;
    /// thêm: chưa giao, và Order_Tracking chưa có sự kiện nào hoặc cập nhật lần cuối trước <paramref name="nowVn"/> quá <paramref name="staleHours"/> giờ.
    /// Tác vụ cũ có lúc cập nhật UpdateDate mà không lấy được sự kiện (18/11/2026: bill DHL SIN 6193153… UpdateDate 09:53, LastEvent NULL,
    /// DHL vẫn có sự kiện) → chưa có sự kiện thì luôn hỏi DHL.
    /// </summary>
    public static string? Code(OrderTrack order, DateTime nowVn, int staleHours)
    {
        var awb = order.ConnectAwb?.Trim();
        if (string.IsNullOrEmpty(awb) || !char.IsAsciiDigit(awb[0])) return null;
        if (order.CarrierName?.TrimStart().StartsWith("DHL", StringComparison.OrdinalIgnoreCase) != true) return null;
        if (order.Delivered) return null;
        var fresh = order.Track is { Events.Count: > 0 }
            && order.TrackingUpdatedAt is { } updated && nowVn - updated < TimeSpan.FromHours(staleHours);
        return fresh ? null : awb;
    }

    /// <summary>
    /// Kết quả GET /track/shipments → hành trình (mới nhất trước). Sự kiện đọc như Order_Tracking.TrackingData (tác vụ cũ cũng lưu JSON DHL);
    /// đã giao khi shipments[].status.statusCode = "delivered". Không có sự kiện nào → null.
    /// </summary>
    public static HubEzTrack? Parse(string code, string json)
    {
        var events = OrderTrackingData.Parse(json);
        if (events.Count == 0) return null;
        var signed = false;
        try
        {
            if (JsonNode.Parse(json)?["shipments"] is JsonArray shipments)
                signed = shipments.Any(s => string.Equals(s?["status"]?["statusCode"]?.GetValue<string>(), "delivered", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException) { }
        return new HubEzTrack(code, events, signed);
    }

    /// <summary>Ghép hành trình DHL vào bill: database (Order_Tracking) thắng, DHL chỉ thêm sự kiện chưa có (<see cref="LegacyTrackingMapper.Carrier"/>).</summary>
    public static OrderTrack Apply(OrderTrack order, HubEzTrack dhl) =>
        order with { Track = LegacyTrackingMapper.Carrier(dhl, order), Delivered = order.Delivered || dhl.Signed };
}
