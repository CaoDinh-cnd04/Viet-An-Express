using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Application;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Hành trình hệ thống cũ (dbo.Orders + dbo.Order_Tracking) bổ sung DHL trực tiếp (18/11/2026): bill DHL chưa giao mà Order_Tracking
/// chưa có / đã cũ (<see cref="DhlRules.Code"/>) thì hỏi DHL rồi ghép vào — mọi chỗ đọc hành trình (trang tra cứu, hành trình 1 đơn) tự có.
/// DHL tắt / lỗi / hết lượt → giữ nguyên hành trình database.
/// </summary>
internal sealed class DhlOrderTracking(IOrderTracking inner, IDhlTracking dhl, IOptions<DhlOptions> options, TimeProvider clock) : IOrderTracking
{
    public async Task<IReadOnlyDictionary<string, OrderTrack>> FindAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
    {
        var orders = await inner.FindAsync(orderNumbers, cancellationToken);
        if (!dhl.Enabled || orders.Count == 0) return orders;
        var now = VietnamTime.Now(clock);
        var codes = orders.ToDictionary(o => o.Key, o => DhlRules.Code(o.Value, now, options.Value.StaleHours), StringComparer.OrdinalIgnoreCase);
        var wanted = codes.Values.OfType<string>().ToList();
        if (wanted.Count == 0) return orders;
        var tracks = await dhl.TrackAsync(wanted, cancellationToken);
        if (tracks.Count == 0) return orders;
        return orders.ToDictionary(o => o.Key,
            o => codes[o.Key] is { } code && tracks.GetValueOrDefault(code) is { } track ? DhlRules.Apply(o.Value, track) : o.Value,
            StringComparer.OrdinalIgnoreCase);
    }
}
