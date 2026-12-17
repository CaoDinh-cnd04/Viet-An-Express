using VietAnExpress.Shipments.Tracking;

namespace VietAnExpress.Shipments.Pod;

/// <summary>
/// Bọc ngoài cùng hành trình (09/12/2026): bill có POD CS tải lên thì thêm sự kiện "Delivered – received by …" (giờ trên POD, nơi giao)
/// và coi là đã giao. Khách / trang tra cứu chỉ thấy sự kiện này, không thấy file.
/// </summary>
internal sealed class PodOrderTracking(IOrderTracking inner, IPodLog log) : IOrderTracking
{
    public async Task<IReadOnlyDictionary<string, OrderTrack>> FindAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
    {
        var found = await inner.FindAsync(orderNumbers, cancellationToken);
        if (!found.Keys.Any(k => log.Get(k) is not null)) return found;
        var result = new Dictionary<string, OrderTrack>(found, StringComparer.OrdinalIgnoreCase);
        foreach (var (number, track) in found)
            if (log.Get(number) is { } pod) result[number] = WithPod(track, pod);
        return result;
    }

    /// <summary>Thêm sự kiện POD (bỏ qua nếu hành trình đã có sự kiện cùng phút), xếp lại mới nhất trước, đánh dấu đã giao. Hàm thuần — có test.</summary>
    internal static OrderTrack WithPod(OrderTrack track, PodEntry pod)
    {
        var podEvent = new HubEzEvent(pod.DeliveredAt, $"Delivered – received by {pod.Receiver}", pod.Location, null);
        var events = track.Track?.Events ?? [];
        var same = events.Any(e => e.Time is { } t && Math.Abs((t - pod.DeliveredAt).TotalMinutes) < 1
            && e.Description.Contains(pod.Receiver, StringComparison.OrdinalIgnoreCase));
        var merged = same ? events : [.. events.Append(podEvent).OrderByDescending(e => e.Time ?? DateTime.MinValue)];
        return track with { Track = new HubEzTrack(track.Track?.HawbNumber ?? track.OrderNumber, merged, true), Delivered = true };
    }
}
