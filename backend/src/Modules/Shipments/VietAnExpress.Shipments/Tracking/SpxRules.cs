using System.Text.Json.Nodes;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Tra SPX Express Singapore (spx.sg, 25/11/2026 — tạm nối): bill LINEX SIN giao chặng cuối bằng SPX có Orders.ConnectAWB "SPXSG…",
/// tác vụ tracking cũ không tra mã này (Order_Tracking trống). Hàm thuần — có test.
/// </summary>
internal static class SpxRules
{
    private const string Prefix = "SPXSG";

    /// <summary>Giờ Singapore (UTC+8) — giữ giờ địa phương hãng như các nguồn khác.</summary>
    private static readonly TimeSpan SingaporeOffset = TimeSpan.FromHours(8);

    /// <summary>
    /// Mã cần hỏi SPX, null = không hỏi: ConnectAWB bắt đầu bằng "SPXSG" (bỏ ký tự thừa CS gõ kèm, vd "SPXSG06917961359B[]"), chưa giao.
    /// </summary>
    public static string? Code(OrderTrack order)
    {
        var code = new string((order.ConnectAwb ?? "").Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
        return code.StartsWith(Prefix, StringComparison.Ordinal) && code.Length > Prefix.Length && !order.Delivered ? code : null;
    }

    /// <summary>
    /// Kết quả get_order_info → hành trình (mới nhất trước): data.sls_tracking_info.records[] — actual_time (giây Unix), description,
    /// current_location.location_name; đã giao khi có mốc milestone_code 8 (F980 "Delivered"). Mã không có (retcode ≠ 0) / không có sự kiện → null.
    /// </summary>
    public static HubEzTrack? Parse(string code, string json)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return null; }
        if (root?["retcode"]?.GetValue<int>() != 0 || root["data"]?["sls_tracking_info"]?["records"] is not JsonArray records) return null;
        var events = new List<HubEzEvent>();
        var signed = false;
        foreach (var r in records.OfType<JsonObject>())
        {
            var text = OrderTrackingData.Blank(Text(r["description"]));
            if (text is null || r["actual_time"] is not JsonValue t || !t.TryGetValue<long>(out var seconds)) continue;
            var time = DateTimeOffset.FromUnixTimeSeconds(seconds).ToOffset(SingaporeOffset).DateTime;
            events.Add(new HubEzEvent(time, text, OrderTrackingData.Blank(Text(r["current_location"]?["location_name"])), Text(r["tracking_code"])));
            if (r["milestone_code"] is JsonValue m && m.TryGetValue<int>(out var milestone) && milestone == 8) signed = true;
        }
        return events.Count == 0 ? null : new HubEzTrack(code, events.OrderByDescending(e => e.Time).ToList(), signed);
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
