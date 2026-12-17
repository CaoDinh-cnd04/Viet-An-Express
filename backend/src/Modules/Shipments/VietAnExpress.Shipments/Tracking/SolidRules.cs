using System.Globalization;
using System.Text.Json.Nodes;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Tra Solid Logistics (Úc, 08/12/2026): bill đại lý SOLID (Orders.SupplierID 133) có Orders.ConnectAWB là mã Solid / AusPost
/// (8976500073994, 36CB6313319501000935100…) — tác vụ tracking cũ không tra (Order_Tracking trống). Hàm thuần — có test.
/// </summary>
internal static class SolidRules
{
    /// <summary>Mã cần hỏi Solid, null = không hỏi: bill thuộc đại lý Solid, có ConnectAWB (bỏ ký tự thừa CS gõ kèm), chưa giao.</summary>
    public static string? Code(OrderTrack order, IReadOnlySet<int> suppliers)
    {
        if (order.Delivered || order.SupplierId is not { } supplier || !suppliers.Contains(supplier)) return null;
        var code = new string((order.ConnectAwb ?? "").Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
        return code.Length > 0 ? code : null;
    }

    /// <summary>
    /// Kết quả get-tracking-events → hành trình (mới nhất trước): data.events = { mã kiện / nhãn: [{ status, description, date }] } —
    /// gộp mọi kiện, bỏ dòng trùng (cùng giờ + nội dung, các kiện cùng lô hay lặp). Nội dung = description nếu là câu
    /// ("SHIPPING INFORMATION RECEIVED BY AUSTRALIA POST"), là mã ("EDI_SEND", "HELD") thì lấy status ("Air Cargo Sent").
    /// Giờ giữ nguyên như Solid trả. Đã giao khi có sự kiện bắt đầu bằng "Delivered" (chưa thấy mẫu thật — đoán theo AusPost).
    /// success = false ("Consignment No Not Found In System") / không có sự kiện → null.
    /// </summary>
    public static HubEzTrack? Parse(string code, string json)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return null; }
        if (root?["success"] is not JsonValue ok || !ok.TryGetValue<bool>(out var success) || !success
            || root["data"]?["events"] is not JsonObject groups) return null;
        var events = new List<HubEzEvent>();
        foreach (var e in groups.Select(g => g.Value).OfType<JsonArray>().SelectMany(a => a).OfType<JsonObject>())
        {
            var status = OrderTrackingData.Blank(Text(e["status"]));
            var description = OrderTrackingData.Blank(Text(e["description"]));
            var text = description is not null && (description.Contains(' ') || status is null) ? description : status;
            if (text is null) continue;
            DateTime? time = DateTime.TryParseExact(Text(e["date"]), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var t) ? t : null;
            if (events.Any(x => x.Time == time && string.Equals(x.Description, text, StringComparison.OrdinalIgnoreCase))) continue;
            events.Add(new HubEzEvent(time, text, null, null));
        }
        if (events.Count == 0) return null;
        var signed = events.Any(e => e.Description.StartsWith("Delivered", StringComparison.OrdinalIgnoreCase));
        return new HubEzTrack(code, events.OrderByDescending(e => e.Time).ToList(), signed);
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
