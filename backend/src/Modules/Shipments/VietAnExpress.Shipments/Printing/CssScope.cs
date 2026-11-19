using System.Text;

namespace VietAnExpress.Shipments.Printing;

/// <summary>
/// Gói CSS của 1 mẫu in vào trong 1 khung (vd shipping mark in kèm bill A4 — 11/11/2026): mỗi selector thêm tiền tố khung,
/// <c>body</c> thành chính khung, bỏ <c>@page</c> (khổ giấy do trang chứa quyết định), <c>@media</c> giữ nguyên và gói phần bên trong.
/// Chỉ dành cho CSS viết tay của các mẫu in (không có chuỗi chứa ngoặc nhọn). Hàm thuần — có test.
/// </summary>
internal static class CssScope
{
    /// <param name="bodyScope">Thay cho <c>body</c> (mặc định = <paramref name="scope"/>). Trang in theo từng đơn (14/11/2026) truyền "div.d-bill" cho khung ".d-bill":
    /// selector viết từ <c>body</c> giữ hơn 1 thẻ so với selector không có body — như trong trang gốc.</param>
    public static string Prefix(string css, string scope, string? bodyScope = null)
    {
        bodyScope ??= scope;
        var src = StripComments(css);
        var sb = new StringBuilder();
        var i = 0;
        while (i < src.Length)
        {
            var open = src.IndexOf('{', i);
            if (open < 0) break;
            var prelude = src[i..open].Trim();
            var close = MatchingBrace(src, open);
            var inner = src[(open + 1)..close];
            if (prelude.StartsWith("@media", StringComparison.OrdinalIgnoreCase))
                sb.Append(prelude).Append(" {\n").Append(Prefix(inner, scope, bodyScope)).Append("}\n");
            else if (!prelude.StartsWith('@'))
                sb.Append(Selectors(prelude, scope, bodyScope)).Append(" {").Append(inner).Append("}\n");
            // @page, @font-face… : bỏ
            i = close + 1;
        }
        return sb.ToString();
    }

    private static string Selectors(string prelude, string scope, string bodyScope) =>
        string.Join(", ", prelude.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).Select(s =>
            s == "body" ? bodyScope
            : s.StartsWith("body ", StringComparison.Ordinal) || s.StartsWith("body.", StringComparison.Ordinal) ? bodyScope + s[4..]
            : $"{scope} {s}"));

    private static int MatchingBrace(string s, int open)
    {
        var depth = 0;
        for (var i = open; i < s.Length; i++)
        {
            if (s[i] == '{') depth++;
            else if (s[i] == '}' && --depth == 0) return i;
        }
        throw new FormatException("CSS thiếu dấu }");
    }

    private static string StripComments(string css)
    {
        var sb = new StringBuilder(css.Length);
        for (var i = 0; i < css.Length; i++)
        {
            if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*')
            {
                var end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) break;
                i = end + 1;
                continue;
            }
            sb.Append(css[i]);
        }
        return sb.ToString();
    }
}
