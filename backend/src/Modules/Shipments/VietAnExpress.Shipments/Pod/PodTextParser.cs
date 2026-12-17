using System.Globalization;
using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.Pod;

/// <summary>Thông tin đọc được từ file POD — CS xem lại / sửa trước khi lưu. Ô không đọc được = null.</summary>
internal sealed record PodFields(string? Bill, bool Delivered, DateTime? DeliveredAt, string? Receiver, string? Location);

/// <summary>
/// Đọc chữ của POD dạng "NHÃN : giá trị" (mẫu Detrack — 3PEX Singapore, 09/12/2026): số bill (TRACKING NO. / D.O. #), STATUS,
/// người ký + giờ (SUBMITTED BY : RAHIM at 2026-12-08 04:26 PM; thiếu thì DATE TIME), nơi giao = dòng cuối địa chỉ DELIVER TO bỏ mã bưu chính.
/// Giờ giữ giờ địa phương ghi trên POD như hành trình hãng. Hàm thuần — có test.
/// </summary>
internal static partial class PodTextParser
{
    public static PodFields Parse(string? text)
    {
        text ??= "";
        var bill = Value(TrackingNo(), text) ?? Value(DeliveryOrderNo(), text);
        var status = Value(Status(), text);
        var delivered = status is not null && status.Contains("DELIVER", StringComparison.OrdinalIgnoreCase)
            && !status.Contains("UNDELIVER", StringComparison.OrdinalIgnoreCase) && !status.Contains("FAIL", StringComparison.OrdinalIgnoreCase);

        string? receiver = null;
        DateTime? at = null;
        if (SubmittedBy().Match(text) is { Success: true } s)
        {
            receiver = Clean(s.Groups[1].Value);
            at = Time(s.Groups[2].Value, "yyyy-MM-dd hh:mm tt", "yyyy-MM-dd h:mm tt", "yyyy-MM-dd HH:mm");
        }
        if (at is null && DateTimeLine().Match(text) is { Success: true } d)
            at = Time(Regex.Replace(d.Groups[1].Value, @"\s+", " "), "dd-MMM yyyy, hh:mm tt", "d-MMM yyyy, h:mm tt", "dd-MMM yyyy, h:mm tt");

        return new PodFields(bill, delivered, at, receiver, Location(text));
    }

    /// <summary>Dòng cuối địa chỉ giao ("SINGAPORE  349565") bỏ số → "Singapore".</summary>
    private static string? Location(string text)
    {
        if (DeliverTo().Match(text) is not { Success: true } m) return null;
        var last = m.Groups[1].Value.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0);
        if (last is null) return null;
        var place = Clean(Regex.Replace(last, @"\d+", " "));
        return place is null ? null : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(place.ToLowerInvariant());
    }

    private static string? Value(Regex regex, string text) => regex.Match(text) is { Success: true } m ? Clean(m.Groups[1].Value) : null;

    private static string? Clean(string value)
    {
        var v = Regex.Replace(value, @"\s+", " ").Trim().Trim(',', ' ');
        return v.Length == 0 || v.Equals("N/A", StringComparison.OrdinalIgnoreCase) ? null : v;
    }

    private static DateTime? Time(string value, params string[] formats) =>
        DateTime.TryParseExact(value.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var t) ? t : null;

    [GeneratedRegex(@"TRACKING\s+NO\.?\s*:\s*([A-Za-z0-9-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex TrackingNo();

    [GeneratedRegex(@"D\.O\.\s*#\s*:\s*([A-Za-z0-9-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DeliveryOrderNo();

    [GeneratedRegex(@"(?m)\bSTATUS\s*:\s*(.+?)\s*$")]
    private static partial Regex Status();

    [GeneratedRegex(@"SUBMITTED\s+BY\s*:\s*(.+?)\s+at\s+(\d{4}-\d{2}-\d{2}\s+\d{1,2}:\d{2}(?:\s*[AP]M)?)", RegexOptions.IgnoreCase)]
    private static partial Regex SubmittedBy();

    [GeneratedRegex(@"DATE\s+TIME\s*:\s*(?:[A-Za-z]{3},\s*)?(\d{1,2}-[A-Za-z]{3}\s+\d{4},\s*\d{1,2}:\d{2}\s*[AP]M)", RegexOptions.IgnoreCase)]
    private static partial Regex DateTimeLine();

    [GeneratedRegex(@"(?s)DELIVER\s+TO\s*:\s*(?:INSTRUCTIONS\s*:)?(.*?)\n\s*NO\.\s+SKU", RegexOptions.IgnoreCase)]
    private static partial Regex DeliverTo();
}
