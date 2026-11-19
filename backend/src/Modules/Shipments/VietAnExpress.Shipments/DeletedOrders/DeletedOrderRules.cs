using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OrderData;

namespace VietAnExpress.Shipments.DeletedOrders;

internal static class DeletedOrderErrors
{
    public const int ReasonMax = 500;

    public static readonly Error ReasonRequired = Error.Validation("ORDER_DELETE_REASON_REQUIRED", "Vui lòng nhập lý do xóa đơn");
    public static readonly Error ReasonTooLong = Error.Validation("ORDER_DELETE_REASON_TOO_LONG", $"Lý do xóa tối đa {ReasonMax} ký tự");
    public static readonly Error StaffOnly = Error.Forbidden("ORDER_DELETE_STAFF_ONLY",
        "Chỉ nhân viên Việt An được xóa / khôi phục đơn — khách hàng vui lòng gửi yêu cầu xóa đơn cho CS");
    public static readonly Error AlreadySent = Error.BusinessRule("ORDER_ALREADY_SENT",
        "Đơn đã đi (đã có ngày gửi / đã phát) — không xóa được, vui lòng gửi yêu cầu hỗ trợ cho CS");
    public static readonly Error InWarehouse = Error.BusinessRule("ORDER_IN_WAREHOUSE",
        "Đơn đã được kho Việt An nhận khai thác — không xóa được, vui lòng liên hệ CS");
}

/// <summary>
/// Đơn nào được xóa (12/11/2026): chỉ đơn chưa đi — chưa có Ngày gửi, chưa có POD — và kho chưa nhận vào dbo.Orders (kiểm tra riêng).
/// Hàm thuần — có test.
/// </summary>
internal static class DeletedOrderRules
{
    public static bool IsWaiting(LegacyOrder o) => o.SentDate is null && string.IsNullOrWhiteSpace(o.Pod);

    /// <summary>Lý do đã bỏ khoảng trắng 2 đầu, hoặc lỗi nếu trống / quá dài.</summary>
    public static Result<string> Reason(string? reason)
    {
        var text = (reason ?? "").Trim();
        if (text.Length == 0) return Result.Failure<string>(DeletedOrderErrors.ReasonRequired);
        if (text.Length > DeletedOrderErrors.ReasonMax) return Result.Failure<string>(DeletedOrderErrors.ReasonTooLong);
        return text;
    }
}
