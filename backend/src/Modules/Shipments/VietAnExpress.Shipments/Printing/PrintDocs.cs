using System.Net;
using System.Text;
using VietAnExpress.Shipments.Catalog;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.Printing;

/// <summary>Loại chứng từ in — khớp PRINT_DOCUMENTS của frontend (web/src/features/orders/constants.ts).</summary>
internal static class PrintDocs
{
    public const string BillA4 = "bill-a4";
    /// <summary>Bill A4 bỏ liên 1 (liên người gửi + điều khoản): chỉ liên 2-3 + shipping mark — tùy chọn của In hàng loạt (11/11/2026).</summary>
    public const string BillA4NoShipperCopy = "bill-a4-23";
    /// <summary>Bill A4 chỉ liên 2-3: bỏ liên 1 và không in kèm shipping mark — ô con "Chỉ liên 2-3" của In hàng loạt (12/11/2026).</summary>
    public const string BillA4SlipsOnly = "bill-a4-23-only";
    public const string Invoice = "invoice";
    public const string Cvck = "cvck";
    /// <summary>Nhãn A6: chỉ shipping mark (1 nhãn / kiện để dán thùng).</summary>
    public const string LabelA6 = "label-a6";

    public static readonly string[] All = [BillA4, BillA4NoShipperCopy, BillA4SlipsOnly, Invoice, Cvck, LabelA6];

    /// <summary>Bill A4 (đủ 3 liên / bỏ liên 1 / chỉ liên 2-3) — cùng CSS, nút copy ảnh.</summary>
    public static bool IsBillA4(string doc) => doc is BillA4 or BillA4NoShipperCopy or BillA4SlipsOnly;

    /// <summary>Chứng từ có shipping mark (nhãn A6, bill A4 in kèm mark) — hiện nút ẩn / hiện người gửi trên mark.</summary>
    public static bool HasShippingMark(string doc) => doc is BillA4 or BillA4NoShipperCopy or LabelA6;

    /// <summary>"bill-a4,invoice" → danh sách loại (bỏ trùng, theo thứ tự chuẩn của <see cref="All"/>); loại lạ giữ lại để validator báo lỗi.</summary>
    public static IReadOnlyList<string> Parse(string? doc)
    {
        var picked = (doc ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        return [.. All.Where(picked.Contains), .. picked.Where(d => !All.Contains(d))];
    }
}
