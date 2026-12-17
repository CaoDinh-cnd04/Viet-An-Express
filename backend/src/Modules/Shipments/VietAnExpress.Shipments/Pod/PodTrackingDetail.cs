using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace VietAnExpress.Shipments.Pod;

/// <summary>
/// POD → HTML hành trình CS gõ tay ở CMS (dbo.Order_TrackingDetail.Detail — ô soạn HTML cột Ghi chú của "Đơn hàng - VIEW", trang tracking cũ
/// hiện qua p_Orders_List_Tracking). Cùng mẫu bảng CMS: dòng ngày nền xám (colspan 3) rồi các dòng giờ | nội dung | nơi, mới nhất trên cùng.
/// Thêm / thay dòng POD, giữ nguyên phần CS đã gõ. Hàm thuần — có test.
/// </summary>
internal static partial class PodTrackingDetail
{
    public const string Marker = "Delivered – received by";

    /// <summary>
    /// Cột POD của danh sách đơn CMS (dbo.Orders.BOD — có giá trị = đã giao), theo mẫu CS hay gõ:
    /// "16/11/2026 11:21, Delivered - Signed for by : tên". Tối đa 500 ký tự (độ dài cột).
    /// </summary>
    public static string Bod(PodEntry pod)
    {
        var text = $"{pod.DeliveredAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}, Delivered - Signed for by : {pod.Receiver}";
        return text.Length > 500 ? text[..500] : text;
    }

    public static string Merge(string? detail, PodEntry pod)
    {
        var html = Remove(detail);
        var date = pod.DeliveredAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var row = Row(pod);
        if (html.Length == 0)
            return $"<table border=\"1\" cellspacing=\"0\" cellpadding=\"6\">\n    <tbody>\n{Header(date)}\n{row}\n    </tbody>\n</table>";
        if (TbodyOpen().Match(html) is not { Success: true } tbody)
            return $"<table border=\"1\" cellspacing=\"0\" cellpadding=\"6\">\n    <tbody>\n{Header(date)}\n{row}\n    </tbody>\n</table>\n{html}";
        var at = tbody.Index + tbody.Length;
        // Dòng đầu bảng đã là ngày giao → thêm ngay dưới dòng ngày đó, không lặp ngày.
        if (FirstHeader().Match(html, at) is { Success: true } first && first.Index == at && first.Groups[1].Value.Trim() == date)
            return html.Insert(first.Index + first.Length, "\n" + row);
        return html.Insert(at, $"\n{Header(date)}\n{row}");
    }

    /// <summary>Bỏ dòng POD portal đã ghi (nhận theo chữ <see cref="Marker"/>) và dòng ngày bị bỏ trống sau đó; bảng không còn dòng nào → "".</summary>
    public static string Remove(string? detail)
    {
        var html = PodRow().Replace(detail ?? "", "");
        html = EmptyHeader().Replace(html, "");
        return RowTag().IsMatch(html) || TableTag().Matches(html).Count == 0 && html.Trim().Length > 0 ? html.Trim() : "";
    }

    private static string Header(string date) =>
        $"        <tr>\n            <td colspan=\"3\" style=\"background-color:#d3d3d3;font-weight:bold;\">{date}</td>\n        </tr>";

    private static string Row(PodEntry pod) =>
        $"        <tr>\n            <td>{pod.DeliveredAt.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}</td>\n" +
        $"            <td>{WebUtility.HtmlEncode($"{Marker} {pod.Receiver}")}</td>\n" +
        $"            <td>{WebUtility.HtmlEncode(pod.Location ?? "")}</td>\n        </tr>";

    [GeneratedRegex(@"<tbody[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex TbodyOpen();

    [GeneratedRegex(@"\s*<tr>\s*<td\s+colspan=""3""[^>]*>([^<]*)</td>\s*</tr>", RegexOptions.IgnoreCase)]
    private static partial Regex FirstHeader();

    [GeneratedRegex(@"\s*<tr>\s*<td>[^<]*</td>\s*<td>Delivered – received by[^<]*</td>\s*<td>[^<]*</td>\s*</tr>", RegexOptions.IgnoreCase)]
    private static partial Regex PodRow();

    /// <summary>Dòng ngày ngay sau đó là dòng ngày khác / hết bảng (không còn sự kiện).</summary>
    [GeneratedRegex(@"\s*<tr>\s*<td\s+colspan=""3""[^>]*>[^<]*</td>\s*</tr>(?=\s*(?:<tr>\s*<td\s+colspan=""3""|</tbody>))", RegexOptions.IgnoreCase)]
    private static partial Regex EmptyHeader();

    [GeneratedRegex(@"<tr[\s>]", RegexOptions.IgnoreCase)]
    private static partial Regex RowTag();

    [GeneratedRegex(@"<table[\s>]", RegexOptions.IgnoreCase)]
    private static partial Regex TableTag();
}
