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

/// <summary>Tạo (<see cref="Id"/> null) hoặc sửa đơn nháp từ form tạo đơn.</summary>
internal sealed record SaveDraftCommand(long? Id, DraftInput Draft) : IRequest<Result<DraftDto>>;

internal sealed class SaveDraftHandler(ShipmentsDbContext db, OrderAccess access, IGeoLookup geo, TimeProvider clock, ICustomersApi customers)
    : IRequestHandler<SaveDraftCommand, Result<DraftDto>>
{
    public async Task<Result<DraftDto>> Handle(SaveDraftCommand cmd, CancellationToken ct)
    {
        var payload = cmd.Draft.ReadPayload();
        if (payload is null) return OrderErrors.InvalidPayload;
        var writer = await access.WriterAsync(ct);
        if (writer.IsFailure) return writer.Error;
        if (!ShipperTaxIdRule.Valid(payload.Shipper.TaxId, writer.Value.TaxCode))
            return Error.Validation(ShipperTaxIdRule.Code, ShipperTaxIdRule.Message);
        if (await access.ExistingCustomerAsync(writer.Value.LegacyCustomerId, writer.Value.IsNew, payload.Shipper.Tel, ct) is { } exists)
            return exists;
        // 1 khách mới = 1 người gửi (09/12/2026): người gửi khác thì nhân viên phải tạo khách mới riêng.
        if (writer.Value.IsNew && await NewCustomerSender.HolderAsync(db, writer.Value, cmd.Id, ct) is { } holder
            && customers.IsOtherSender(holder, NewCustomerSender.Of(payload.Shipper)))
            return NewCustomerSender.OtherSender(holder);

        LegacyOrder? existing = null;
        if (cmd.Id is { } id)
        {
            var scope = await access.ScopeAsync(ct);
            existing = await access.Apply(db.Drafts(), scope).FirstOrDefaultAsync(o => o.Id == id, ct);
            if (existing is null) return OrderErrors.DraftNotFound;
        }

        var today = VietnamTime.ToVietnam(clock.GetUtcNow()).Date;
        var countries = await LegacyCountryLookup.LoadAsync(db, ct);
        // Form gửi sẵn mã nước → không cần danh sách nước quốc tế (tải 1,4 MB từ cdn.jsdelivr.net khi chưa có trong bộ nhớ đệm —
        // mạng chậm làm lưu nháp mất ~20 giây, 23/11/2026). Chỉ tải khi thiếu mã (nháp cũ).
        var countryCode = RemoteAreaColumns.CountryCode(payload,
            payload.Receiver.CountryCode.Trim().Length == 2 ? [] : await geo.GetCountriesAsync(ct));
        var legacyCountry = LegacyCountryLookup.Find(countries, countryCode, payload.Receiver.Country);
        var fresh = DraftOrders.Build(payload, writer.Value, today, legacyCountry?.Id, legacyCountry?.Name);

        var saved = existing ?? fresh;
        Error? failure = null;
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            failure = null;
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (existing is not null)
            {
                // Người khác vừa in / xoá nháp này → không ghi đè đơn đã cấp bill.
                if (!await DraftStore.LockAsync(db, existing.Id, ct))
                {
                    failure = OrderErrors.DraftChanged;
                    return;
                }
                fresh.Id = existing.Id;
                fresh.CreateDate = existing.CreateDate;
                // Sửa nháp không đổi người tạo (tài khoản chính sửa nháp của nhân viên thì nháp vẫn của nhân viên đó).
                fresh.CustomerStaffId = existing.CustomerStaffId;
                fresh.CreateUser = existing.CreateUser;
                access.StampModifier(fresh);
                db.Entry(existing).CurrentValues.SetValues(fresh);
                await DraftStore.RemoveLinesAsync(db, existing.Id, ct);
                await db.SaveChangesAsync(ct);
                await LegacyOrderLinesWriter.AddAsync(db, [(existing, payload)], ct);
            }
            else
            {
                // Nháp của tài khoản con: ghi người tạo ngay để tài khoản con chỉ thấy nháp của mình.
                access.StampCreator(fresh);
                db.LegacyOrders.Add(fresh);
                await db.SaveChangesAsync(ct);
                await LegacyOrderLinesWriter.AddAsync(db, [(fresh, payload)], ct);
            }
            await tx.CommitAsync(ct);
        });
        // Khách mới: lưu nháp chưa ghi người gửi vào hồ sơ TCustomer — chỉ khi in bill (PrintDraft, 23/11/2026).
        if (failure is not null) return failure;

        var (packages, items) = await DraftStore.LinesAsync(db, [saved.Id], ct);
        return DraftOrders.ToDto(saved, packages[(int)saved.Id].ToList(), items[(int)saved.Id].ToList());
    }
}
