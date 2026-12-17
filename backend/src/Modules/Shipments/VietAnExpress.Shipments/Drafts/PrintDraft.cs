using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Drafts;

/// <summary>
/// In &amp; cấp bill: cấp số vận đơn cho chính dòng MaVanDon chưa in (Status 0 → 1), trong 1 transaction có khóa dòng.
/// Tuyến mỗi kiện 1 bill: đơn nhiều kiện tách thêm dòng MaVanDon cho kiện 2 trở đi (<see cref="PackageBills"/>).
/// </summary>
internal sealed record PrintDraftCommand(long Id) : IRequest<Result<PrintDraftResponse>>;

internal sealed class PrintDraftHandler(
    ShipmentsDbContext db, OrderAccess access, ILegacyOrderNumberAllocator numbers, IRemoteAreaLookup remoteAreas,
    IGeoLookup geo, TimeProvider clock, ICustomersApi customers)
    : IRequestHandler<PrintDraftCommand, Result<PrintDraftResponse>>
{
    public async Task<Result<PrintDraftResponse>> Handle(PrintDraftCommand cmd, CancellationToken ct)
    {
        var scope = await access.ScopeAsync(ct);
        var customerId = await access.Apply(db.Drafts(), scope).Where(o => o.Id == cmd.Id).Select(o => new { o.CustomerId, o.SenderName, o.SenderPhone, o.SenderAddress, o.CustomerName, o.CreateUser }).FirstOrDefaultAsync(ct);
        if (customerId is null) return OrderErrors.DraftNotFound;
        // Khách mới CS / quản trị tạo, chưa gán NV kinh doanh → bill sẽ in tên CS ở mục NV kinh doanh: bắt gán trước (19/11/2026).
        var owner = customerId.CustomerId is { } cid ? await customers.GetByIdAsync(cid, ct) : null;
        if (owner?.SalesPending == true) return OrderErrors.SalesNotAssigned;
        // Khách đã có hồ sơ: PM / CMS gán bill theo đúng tên khách → tên trên đơn phải là tên hồ sơ lúc in (nháp có thể lưu từ trước khi CS đổi tên).
        var profileName = owner is { IsNew: false, CompanyName.Length: > 0 } ? owner.CompanyName : null;
        if (owner is not null && OrderAccess.DraftedAsNewCustomer(owner, customerId.CustomerName, customerId.SenderName, customerId.CreateUser))
            owner = owner with { IsNew = true, ManagerId = (await customers.GetAccountManagerAsync(owner.Id, ct))?.Id };
        // Tạo trước transaction (kết nối khác); in lỗi thì dòng trống được dùng lại lần sau.
        var splitId = owner is { IsNew: true } ? await access.SplitNewCustomerAsync(owner, customerId.SenderName, customerId.SenderPhone, customerId.SenderAddress, ct) : null;
        if (splitId == 0) return OrderErrors.NewCustomerPaused;
        var legacyCountries = await LegacyCountryLookup.LoadAsync(db, ct);
        var today = VietnamTime.ToVietnam(clock.GetUtcNow()).Date;

        var issued = new List<LegacyOrder>();
        OrderPayload? printed = null;
        Error? failure = null;
        var moved = 0;
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            failure = null;
            moved = 0;
            issued.Clear();
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Khóa đơn rồi mới đọc / kiểm tra: 2 người bấm In cùng lúc → người sau chờ, thấy đơn đã in và báo lỗi,
            // không cấp thêm số mới đè lên bill người trước đã nhận; ai đang sửa / xoá nháp cũng phải chờ.
            if (!await DraftStore.LockAsync(db, cmd.Id, ct))
            {
                failure = OrderErrors.DraftChanged;
                return;
            }
            var order = await db.Drafts().FirstAsync(o => o.Id == cmd.Id, ct);
            // 13/11/2026 bỏ kiểm tra DraftOrders.IsReady ở đây (còn bắt cân > 0 dù cân không bắt buộc từ 12/11, và chỉ báo câu chung
            // "chưa khai đủ thông tin"): PrintReadiness bên dưới kiểm tra đủ các ô đó và nêu đúng tên ô còn thiếu.

            var (packages, items) = await DraftStore.LinesAsync(db, [order.Id], ct);
            var packageLines = packages[(int)order.Id].ToList();
            var itemLines = items[(int)order.Id].ToList();
            var payload = OrderCopy.FromLegacy(order, packageLines, itemLines);
            // Kiểm tra đủ ô bắt buộc như form tạo đơn — nháp lưu dở (vd chưa chọn hub) không được cấp bill.
            var missing = PrintReadiness.Missing(payload);
            if (missing.Count > 0)
            {
                failure = Error.BusinessRule("DRAFT_NOT_READY", $"Đơn còn thiếu: {string.Join(", ", missing)} — mở đơn, hoàn tất rồi bấm In");
                return;
            }
            // Khách mới trùng số điện thoại khách đã có → không cấp bill. Hồ sơ khách mới chỉ ghi người gửi khi in (23/11/2026)
            // nên so theo điện thoại người gửi trên đơn, không theo hồ sơ.
            if (owner is { IsNew: true } && splitId is null && await access.ExistingCustomerAsync(owner.Id, true, payload.Shipper.Tel, ct) is { } exists)
            {
                failure = exists;
                return;
            }
            var taxValidation = new ReceiverTaxValidator().Validate(payload.Receiver);
            if (!taxValidation.IsValid)
            {
                failure = Error.Validation("RECEIVER_TAX_INVALID", taxValidation.Errors[0].ErrorMessage);
                return;
            }
            // MST / CCCD người gửi (16/12/2026): nháp lưu trước khi có quy tắc vẫn phải đúng dạng mới in được.
            if (!ShipperTaxIdRule.Valid(payload.Shipper.TaxId, owner?.TaxCode))
            {
                failure = Error.Validation(ShipperTaxIdRule.Code, ShipperTaxIdRule.Message);
                return;
            }

            var split = PackageBills.Needed(order, packageLines);
            if (split && PackageBills.Problem(packageLines, itemLines) is { } problem)
            {
                failure = Error.BusinessRule("DRAFT_NOT_READY", problem);
                return;
            }

            // VSVX (bảng tĩnh, có cache) ghi vào đơn như hệ thống cũ.
            // Tên nước lưu theo dbo.Countries ("Korea, South", 20/11/2026) không khớp danh sách nước quốc tế → lấy mã theo ConsigneeCountryID.
            // Mã nước: theo đơn → theo dbo.Countries (ConsigneeCountryID) → cuối cùng mới tải danh sách nước quốc tế (mạng ngoài, chậm — 23/11/2026).
            var countryCode = RemoteAreaColumns.CountryCode(payload, []) is { Length: > 0 } byCode ? byCode
                : LegacyCountryLookup.CodeOf(legacyCountries, order.ConsigneeCountryId, order.ConsigneeCountry)
                  ?? RemoteAreaColumns.CountryCode(payload, await geo.GetCountriesAsync(ct));
            var remote = await remoteAreas.FindAsync(countryCode, payload.Receiver.Postal, payload.Receiver.City, ct);

            // Cấp số trong transaction: khóa dãy số tới khi commit (không trùng giữa các lần in trên portal).
            var bills = split ? PackageBills.Split(packageLines, itemLines) : [];
            var codes = await numbers.NextAsync(Math.Max(1, bills.Count), ct);
            order.OrderNumber = codes[0];
            if (splitId is { } newId)
            {
                order.CustomerId = newId;
                // Nháp khác cùng người gửi đi theo khách mới tách ra, không bị bỏ lại ở khách cũ (09/12/2026 — ca XYPEX / SHUNKAI).
                var sender = NewCustomerSender.Of(payload.Shipper);
                var sameSender = (await db.Drafts()
                        .Where(o => o.CustomerId == customerId.CustomerId && o.Id != order.Id && o.SenderPhone != null && o.SenderPhone != "")
                        .ToListAsync(ct))
                    .Where(o => !customers.IsOtherSender(sender, new NewCustomerInfo(o.SenderName, null, o.SenderPhone, o.SenderAddress, null, null)))
                    .ToList();
                foreach (var draft in sameSender) draft.CustomerId = newId;
                moved = sameSender.Count;
            }
            else if (profileName is not null) order.CustomerName = profileName;
            order.VaBill = null; // như hệ thống cũ; mã bill hiển thị = OrderNumber (nháp cũ còn tiền tố chi nhánh thì xóa luôn)
            order.Status = LegacyOrder.IssuedStatus;
            order.CreateDate = today;
            order.ModifyDate = today;
            access.StampModifier(order);
            RemoteAreaColumns.Apply(order, remote);
            issued.Add(order);
            if (split)
            {
                for (var i = 1; i < bills.Count; i++)
                {
                    var copy = (LegacyOrder)db.Entry(order).CurrentValues.ToObject();
                    copy.Id = 0;
                    copy.OrderNumber = codes[i];
                    issued.Add(copy);
                }
                for (var i = 0; i < bills.Count; i++) PackageBills.Apply(issued[i], bills[i], i, bills.Count);
                db.LegacyOrders.AddRange(issued.Skip(1));
                await DraftStore.RemoveLinesAsync(db, order.Id, ct);
                await db.SaveChangesAsync(ct); // có MaVanDon.ID rồi mới ghi kiện / dòng hàng của từng bill
                for (var i = 0; i < bills.Count; i++)
                {
                    var orderId = checked((int)issued[i].Id);
                    bills[i].Package.OrderId = orderId;
                    foreach (var item in bills[i].Items) item.OrderId = orderId;
                    db.LegacyPackageLines.Add(bills[i].Package);
                    db.LegacyInvoiceLines.AddRange(bills[i].Items);
                }
            }
            printed = payload;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
        if (failure is not null) return failure;
        // Khách mới: in bill mới ghi người gửi vào hồ sơ TCustomer (23/11/2026 — trước ghi từ lúc lưu nháp, nháp chưa tính là khách mới).
        if (owner is { IsNew: true } && printed is not null)
        {
            var target = splitId ?? owner.Id;
            // Tên hồ sơ vừa ghi có thể khác tên trên các bill của khách (trùng tên khách khác, đổi tên) → ghi lại cho khớp.
            if (await access.FillNewCustomerAsync(target, printed, ct) is { } name)
                await db.LegacyOrders.Where(o => o.CustomerId == target && o.CustomerName != name)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.CustomerName, name), ct);
            if (splitId is { } newId) await access.KeepManagerAsync(newId, owner, ct);
        }
        // Hệ thống cũ chèn trùng số ngay sau khi commit → cấp số khác trước khi khách nhận bill.
        var reissued = await numbers.ReissueTakenAsync([.. issued.Select(o => o.Id)], ct);
        var billCodes = issued.Select(o => reissued.GetValueOrDefault(o.Id) ?? LegacyOrderView.BillOf(o)
            ?? o.OrderNumber!.Value.ToString(CultureInfo.InvariantCulture)).ToList();
        var bill = string.Join(", ", billCodes);
        return new PrintDraftResponse(splitId is null
            ? $"Đã cấp mã vận đơn {bill}"
            : $"Đã cấp mã vận đơn {bill} — người gửi khác khách đang làm nên đã lưu thành khách mới riêng, xem đơn ở Tất cả đơn hàng"
              + (moved > 0 ? $"; {moved} đơn nháp cùng người gửi cũng chuyển sang khách mới đó" : ""), billCodes[0], billCodes);
    }
}
