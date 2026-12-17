namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Hành trình hệ thống cũ bổ sung Solid Logistics (Úc, 08/12/2026): bill đại lý Solid chưa giao (<see cref="SolidRules.Code"/>)
/// thì hỏi Solid theo ConnectAWB rồi ghép vào — database thắng, Solid chỉ thêm sự kiện chưa có (<see cref="LegacyTrackingMapper.Carrier"/>).
/// Solid tắt / lỗi → giữ nguyên hành trình.
/// </summary>
internal sealed class SolidOrderTracking(IOrderTracking inner, ISolidTracking solid) : IOrderTracking
{
    public async Task<IReadOnlyDictionary<string, OrderTrack>> FindAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken)
    {
        var orders = await inner.FindAsync(orderNumbers, cancellationToken);
        if (!solid.Enabled || orders.Count == 0) return orders;
        var codes = orders.ToDictionary(o => o.Key, o => SolidRules.Code(o.Value, solid.SupplierIds), StringComparer.OrdinalIgnoreCase);
        var wanted = codes.Values.OfType<string>().ToList();
        if (wanted.Count == 0) return orders;
        var tracks = await solid.TrackAsync(wanted, cancellationToken);
        if (tracks.Count == 0) return orders;
        return orders.ToDictionary(o => o.Key,
            o => codes[o.Key] is { } code && tracks.GetValueOrDefault(code) is { } track ? DhlRules.Apply(o.Value, track) : o.Value,
            StringComparer.OrdinalIgnoreCase);
    }
}
