using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Drafts;

/// <summary>
/// 1 khách mới = 1 người gửi (09/12/2026): trước cho lưu nháp nhiều người gửi chung 1 khách mới, đơn in trước "chiếm" khách,
/// đơn người gửi khác bị tách sang khách khác lúc in còn nháp cùng người gửi bị bỏ lại ở khách cũ (XYPEX / SHUNKAI 08/12/2026).
/// Nay lưu nháp / import nháp có người gửi khác người đang giữ khách mới thì chặn, nhân viên bấm "Tạo khách mới" để làm người kia.
/// </summary>
internal static class NewCustomerSender
{
    public static NewCustomerInfo Of(OrderPayload.ShipperPart shipper) => new(shipper.Company, null, shipper.Tel, shipper.Address, null, null);

    /// <summary>
    /// Người gửi đang giữ khách mới: hồ sơ đã ghi (đã in bill) → nháp đã lưu sớm nhất (bỏ <paramref name="exceptDraftId"/> — nháp đang sửa).
    /// null = chưa có (nháp đầu tiên).
    /// </summary>
    public static async Task<NewCustomerInfo?> HolderAsync(ShipmentsDbContext db, LegacyCustomerRef customer, long? exceptDraftId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(customer.Phone))
            return new NewCustomerInfo(customer.CompanyName, null, customer.Phone, customer.Address, null, null);
        if (customer.LegacyCustomerId <= 0) return null;
        var except = exceptDraftId ?? 0;
        var draft = await db.Drafts().AsNoTracking()
            .Where(o => o.CustomerId == customer.LegacyCustomerId && o.Id != except && o.SenderPhone != null && o.SenderPhone != "")
            .OrderBy(o => o.Id)
            .Select(o => new { o.SenderName, o.SenderPhone, o.SenderAddress })
            .FirstOrDefaultAsync(ct);
        return draft is null ? null : new NewCustomerInfo(draft.SenderName, null, draft.SenderPhone, draft.SenderAddress, null, null);
    }

    public static string Message(NewCustomerInfo holder) =>
        $"Khách mới này đang làm cho người gửi {holder.CompanyName?.Trim()} ({holder.Phone?.Trim()}) — người gửi khác thì bấm \"Tạo khách mới\"";

    public static Error OtherSender(NewCustomerInfo holder) => Error.BusinessRule("NEW_CUSTOMER_OTHER_SENDER", Message(holder));
}
