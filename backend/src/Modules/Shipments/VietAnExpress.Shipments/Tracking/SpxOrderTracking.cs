namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Hành trình hệ thống cũ bổ sung SPX Express Singapore (25/11/2026 — tạm nối): bill có mã "SPXSG…" chưa giao (<see cref="SpxRules.Code"/>)
/// thì hỏi spx.sg rồi ghép vào — database thắng, SPX chỉ thêm sự kiện chưa có (<see cref="LegacyTrackingMapper.Carrier"/>).
/// SPX tắt / lỗi → giữ nguyên hành trình.
/// </summary>
internal sealed class SpxOrderTracking(IOrderTracking inner, ISpxTracking spx) : IOrderTracking
{
    public async Task<IReadOnlyDictionary<string, OrderTrack>> FindAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
    {
        var orders = await inner.FindAsync(orderNumbers, cancellationToken);
        if (!spx.Enabled || orders.Count == 0) return orders;
        var codes = orders.ToDictionary(o => o.Key, o => SpxRules.Code(o.Value), StringComparer.OrdinalIgnoreCase);
        var wanted = codes.Values.OfType<string>().ToList();
        if (wanted.Count == 0) return orders;
        var tracks = await spx.TrackAsync(wanted, cancellationToken);
        if (tracks.Count == 0) return orders;
        return orders.ToDictionary(o => o.Key,
            o => codes[o.Key] is { } code && tracks.GetValueOrDefault(code) is { } track ? DhlRules.Apply(o.Value, track) : o.Value,
            StringComparer.OrdinalIgnoreCase);
    }
}
