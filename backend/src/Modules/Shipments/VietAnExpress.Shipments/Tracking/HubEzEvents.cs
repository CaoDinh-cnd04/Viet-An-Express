using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>Ghép hành trình HUB-EZ vào hành trình của hệ thống cũ. Hàm thuần, có test.</summary>
internal static class HubEzEvents
{
    /// <summary>
    /// Thứ tự (mới nhất trước): sự kiện giao hàng của hệ thống cũ (POD) nếu có → hành trình hãng (HUB-EZ / Order_Tracking) → các mốc
    /// còn lại của hệ thống cũ (rời kho, tạo vận đơn — luôn xảy ra trước khi hàng tới hãng).
    /// Trùng ưu tiên database (13/11/2026): đơn đã có POD thì giữ dòng "Đã giao hàng" của database, bỏ các dòng đã giao của hãng
    /// ("Delivered", "Delivery"…) — trước giữ cả 2 dòng cùng giờ.
    /// </summary>
    public static IReadOnlyList<OrderEventDto> Merge(IReadOnlyList<OrderEventDto> legacy, HubEzTrack? track, bool hasPod)
    {
        if (track is null || track.Events.Count == 0) return legacy;
        var podFirst = hasPod && legacy.Count > 0;
        var carrier = track.Events
            .Where(e => !podFirst || !IsDeliveredEvent(e.Description))
            .Select(e => new OrderEventDto(e.Time?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? "", e.Description, e.Location));
        return podFirst ? [legacy[0], .. carrier, .. legacy.Skip(1)] : [.. carrier, .. legacy];
    }

    /// <summary>
    /// Sự kiện "đã giao" của hãng: "Delivered", "DELIVERED Signed for by…", "Delivery" (DHL). Không tính "Not delivered", "Undelivered",
    /// "With delivering courier", "Out for delivery", "Delivery exception / attempt". Hàm thuần — có test.
    /// </summary>
    public static bool IsDeliveredEvent(string? description)
    {
        var d = (description ?? "").Trim();
        if (d.Contains("not delivered", StringComparison.OrdinalIgnoreCase) || d.Contains("undelivered", StringComparison.OrdinalIgnoreCase)) return false;
        return d.Contains("delivered", StringComparison.OrdinalIgnoreCase) || string.Equals(d, "Delivery", StringComparison.OrdinalIgnoreCase)
            || d.Equals("Đã giao hàng", StringComparison.OrdinalIgnoreCase);
    }
}
