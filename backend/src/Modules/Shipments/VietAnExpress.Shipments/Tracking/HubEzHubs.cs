using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>Hub nào đi HUB-EZ — so cột Dich_Vu ("Chuyên tuyến|EU") với cấu hình dạng ô Hub ("Chuyên tuyến - EU"). Hàm thuần, có test.</summary>
internal static class HubEzHubs
{
    public static bool Matches(string? serviceName, string rules)
    {
        var service = Normalize((serviceName ?? "").Replace("|", " - ", StringComparison.Ordinal));
        if (service.Length == 0) return false;
        foreach (var raw in rules.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var rule = Normalize(raw);
            if (rule.EndsWith(" - *", StringComparison.Ordinal)
                ? service.StartsWith(rule[..^1], StringComparison.OrdinalIgnoreCase)
                : string.Equals(service, rule, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>"30, 113;1154" → {30, 113, 1154}; bỏ phần không phải số. Hàm thuần — có test.</summary>
    public static IReadOnlySet<int> SupplierIds(string? config) =>
        (config ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(v => int.TryParse(v, out var id) ? id : (int?)null).OfType<int>().ToHashSet();

    /// <summary>
    /// Mã gửi HUB-EZ để tra (13/11/2026): bill đã khai thác thuộc đại lý HUB-EZ (SupplierId của <paramref name="legacy"/> nằm trong <paramref name="suppliers"/>)
    /// → Orders.ConnectAWB (trống thì MaVanDon.Bill_Connect); chưa có dòng Orders hoặc đại lý khác → theo cấu hình hub (dự phòng) với Bill_Connect.
    /// HUB-EZ chỉ nhận mã hãng, không nhận số bill Việt An. Không thuộc HUB-EZ → null. Hàm thuần — có test.
    /// 17/11/2026: hỏi HUB-EZ cả khi Order_Tracking đã có sự kiện — bill DHL đi Singapore rồi LINEX đi tiếp (vd 6186489 đi Auckland):
    /// Order_Tracking chỉ có chặng DHL, chặng LINEX chỉ có ở HUB-EZ; 2 nguồn ghép ở <see cref="LegacyTrackingMapper.Carrier"/>.
    /// </summary>
    public static string? Code(OrderTrack? legacy, IReadOnlySet<int> suppliers, string? serviceName, string? billConnect, string hubRules)
    {
        var connect = string.IsNullOrWhiteSpace(billConnect) ? null : billConnect.Trim();
        if (legacy?.SupplierId is { } supplier && suppliers.Contains(supplier)) return legacy.ConnectAwb ?? connect;
        return connect is not null && Matches(serviceName, hubRules) ? connect : null;
    }

    /// <summary>Gộp khoảng trắng thừa ("Chuyên tuyến  -  EU" = "Chuyên tuyến - EU").</summary>
    private static string Normalize(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
}
