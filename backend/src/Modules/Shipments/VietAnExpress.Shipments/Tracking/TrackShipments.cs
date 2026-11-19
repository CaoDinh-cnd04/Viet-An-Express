using System.Globalization;
using MediatR;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OrderData;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Tra cứu vận đơn công khai (trang ngoài, không đăng nhập) trong dbo.MaVanDon. Tối đa <see cref="MaxBills"/> mã mỗi lần.
/// <paramref name="CustomerCode"/> có giá trị (trang MyTracking /tracking/{mã khách}/...) = chỉ tìm đơn của khách đó;
/// mã khách không tồn tại → không tìm thấy mã nào.
/// </summary>
internal sealed record TrackShipmentsQuery(IReadOnlyList<string> Bills, string? CustomerCode = null) : IRequest<IReadOnlyList<PublicTrackResultDto>>
{
    public const int MaxBills = 10;

    /// <summary>Viết hoa, bỏ khoảng trắng, bỏ trùng, giữ thứ tự nhập.</summary>
    public IReadOnlyList<string> NormalizedBills =>
        Bills.Select(b => (b ?? string.Empty).Trim().ToUpperInvariant())
            .Where(b => b.Length > 0)
            .Distinct()
            .ToList();
}

internal sealed class TrackShipmentsHandler(
    ILegacyBillReader legacyBills, TimeProvider clock, IHubEzTracking hubEz, ICustomersApi customers, IOrderTracking orderTracking)
    : IRequestHandler<TrackShipmentsQuery, IReadOnlyList<PublicTrackResultDto>>
{
    public async Task<IReadOnlyList<PublicTrackResultDto>> Handle(TrackShipmentsQuery q, CancellationToken ct)
    {
        var bills = q.NormalizedBills;
        long? owner = null;
        if (!string.IsNullOrWhiteSpace(q.CustomerCode))
        {
            owner = (await customers.GetByCodeAsync(q.CustomerCode, ct))?.Id;
            if (owner is null) return bills.Select(b => new PublicTrackResultDto(b, Found: false)).ToList();
        }
        var rows = await legacyBills.FindAsync(bills, ct, owner);
        var today = VietnamTime.ToVietnam(clock.GetUtcNow()).Date;
        var matched = bills.Select(bill => (Bill: bill, Row: rows.FirstOrDefault(r => LegacyTrackingMapper.Matches(r, bill)))).ToList();

        // Vận đơn đã khai thác: ngày gửi + hành trình ở dbo.Orders / dbo.Order_Tracking như trang tracking cũ.
        var numbers = matched.Select(m => m.Row?.OrderNumber?.ToString(CultureInfo.InvariantCulture) ?? m.Bill).ToList();
        var orders = await orderTracking.FindAsync(numbers, ct);
        OrderTrack? LegacyOf(LegacyOrder row) =>
            row.OrderNumber is { } n ? orders.GetValueOrDefault(n.ToString(CultureInfo.InvariantCulture)) : null;

        // Đơn đi HUB-EZ (đại lý LINEX ở dbo.Orders, hoặc hub cấu hình): lấy hành trình HUB-EZ 1 lần cho mọi mã (HUB-EZ lỗi → chỉ hành trình cũ).
        var codes = matched.Select(m => m.Row is { } row ? hubEz.CodeFor(LegacyOf(row), row.ServiceName, row.BillConnect)
            : hubEz.CodeFor(orders.GetValueOrDefault(m.Bill), null, null)).ToList();
        var wanted = codes.OfType<string>().ToList();
        var tracks = wanted.Count == 0 ? new Dictionary<string, HubEzTrack>() : await hubEz.TrackAsync(wanted, ct);

        return matched.Select((m, i) =>
            {
                var track = codes[i] is { } code ? tracks.GetValueOrDefault(code) : null;
                return m.Row is { } row
                    ? LegacyTrackingMapper.ToResult(m.Bill, row, today, track, LegacyOf(row))
                    // Không có dòng MaVanDon: tìm ở dbo.Orders (trang MyTracking chỉ nhận đơn của đúng khách).
                    : orders.GetValueOrDefault(m.Bill) is { } order && (owner is null || order.CustomerId == owner)
                        ? LegacyTrackingMapper.FromOrder(m.Bill, order, track)
                        : new PublicTrackResultDto(m.Bill, Found: false);
            })
            .ToList();
    }
}
