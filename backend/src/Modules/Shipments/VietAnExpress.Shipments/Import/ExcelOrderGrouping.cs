using System.Globalization;

namespace VietAnExpress.Shipments.Import;

/// <summary>
/// Mẫu gọn (20/11/2026): đơn nhiều dòng kiện / nhiều mặt hàng ghi thêm dòng ngay dưới, **cùng STT** (hoặc để trống STT và trống
/// phần người nhận), chỉ điền phần kiện / mặt hàng. Gộp các dòng đó vào dòng đầu của đơn: kiện / mặt hàng của dòng sau được đánh số
/// tiếp (Qty_Pack_2, Product_en_2…) để <see cref="ExcelOrderParser"/> đọc như đơn nhiều nhóm cột của mẫu cũ. Hàm thuần — có test.
/// </summary>
internal static class ExcelOrderGrouping
{
    private static readonly string[] PackagePrefixes = ["qty_pack_", "pack_type_", "l_", "w_", "h_", "gw_"];
    private static readonly string[] ProductPrefixes = ["product_en_", "product_vn_", "manufacturer_", "org_country_", "hs_code_", "qty_", "unit_", "unit_price_"];

    /// <summary>Cột của đơn (người nhận, loại hàng…): dòng có 1 trong các cột này là đơn mới khi không có STT.</summary>
    private static readonly string[] OrderColumns = ["cnee_country_code", "cnee_company", "cnee_contact_name", "cnee_tel", "add1", "type", "description"];

    /// <summary>
    /// Cột kiện / mặt hàng không đánh số của mẫu gọn (Qty_Pack, GW, L, W, H, Product_en, Qty, Unit_Price…) = nhóm số 1.
    /// Chỉ áp cho file tạo đơn — bộ đọc Excel dùng chung với file nhập invoice (cột Product_en, Unit… không số).
    /// </summary>
    private static readonly HashSet<string> UnnumberedGroupColumns =
    [
        "qty_pack", "pack_type", "l", "w", "h", "gw",
        "product_en", "product_vn", "manufacturer", "org_country", "qty", "unit", "unit_price"
    ];

    public static string OrderHeader(string header) => UnnumberedGroupColumns.Contains(header) ? $"{header}_1" : header;

    /// <summary>Đổi tên cột không số thành nhóm 1 (tiêu đề + ô) để <see cref="ExcelOrderParser"/> đọc chung với mẫu cũ.</summary>
    public static SheetData WithNumberedColumns(SheetData sheet) => new(
        [.. sheet.Headers.Select(OrderHeader)],
        [.. sheet.Rows.Select(r => new SheetRow(r.Line, r.Cells.ToDictionary(c => OrderHeader(c.Key), c => c.Value)))]);

    public static IReadOnlyList<SheetRow> Group(IReadOnlyList<SheetRow> rows)
    {
        var result = new List<(SheetRow First, Dictionary<string, string> Cells)>();
        foreach (var row in rows)
        {
            if (result.Count > 0 && IsContinuation(row, result[^1].First))
            {
                var cells = result[^1].Cells;
                Append(cells, row, PackagePrefixes);
                Append(cells, row, ProductPrefixes);
                continue;
            }
            result.Add((row, new Dictionary<string, string>(row.Cells)));
        }
        return [.. result.Select(r => new SheetRow(r.First.Line, r.Cells))];
    }

    private static bool IsContinuation(SheetRow row, SheetRow orderStart)
    {
        var stt = row["stt"];
        if (stt.Length > 0) return string.Equals(stt, orderStart["stt"], StringComparison.OrdinalIgnoreCase);
        return OrderColumns.All(c => row[c].Length == 0);
    }

    /// <summary>Thêm các nhóm cột của dòng sau vào đơn, đánh số tiếp sau nhóm lớn nhất đơn đang có.</summary>
    private static void Append(Dictionary<string, string> cells, SheetRow row, string[] prefixes)
    {
        var next = MaxIndex(cells.Keys, prefixes);
        foreach (var n in Indexes(row.Cells.Keys, prefixes))
        {
            next++;
            foreach (var p in prefixes)
                if (row.Cells.TryGetValue($"{p}{n}", out var v)) cells[$"{p}{next}"] = v;
        }
    }

    private static int MaxIndex(IEnumerable<string> keys, string[] prefixes) => Indexes(keys, prefixes).DefaultIfEmpty(0).Max();

    /// <summary>Số nhóm có trong các cột (vd qty_pack_1, gw_3 → 1, 3) — "qty_" không nhận nhầm "qty_pack_1".</summary>
    private static IEnumerable<int> Indexes(IEnumerable<string> keys, string[] prefixes) =>
        keys.SelectMany(k => prefixes
                .Where(p => k.StartsWith(p, StringComparison.Ordinal))
                .Select(p => int.TryParse(k.AsSpan(p.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0))
            .Where(n => n > 0)
            .Distinct()
            .Order();
}
