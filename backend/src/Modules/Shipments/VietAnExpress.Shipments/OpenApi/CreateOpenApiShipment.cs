using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Services;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// POST /open/v1/shipments (OPEN_API.md 6.5). Khóa thật: đổi body thành dữ liệu form tạo đơn rồi chạy đúng luồng Lưu nháp → In &amp; cấp bill
/// của portal (cùng kiểm tra, cùng cách cấp số); khóa thử: lưu trọn ở dbo.ApiSandboxShipment, không ghi MaVanDon.
/// </summary>
internal sealed record CreateOpenApiShipmentCommand(OpenApiKey Key, OpenApiShipmentRequest Body) : IRequest<OpenApiOutcome>;

internal sealed class CreateOpenApiShipmentHandler(
    OpenApiDbContext odb, ShipmentsDbContext db, ISender sender, IServiceHubCatalog catalog, ICustomersApi customers,
    IRemoteAreaLookup remoteAreas, IOptions<CompanyInfo> company, TimeProvider clock)
    : IRequestHandler<CreateOpenApiShipmentCommand, OpenApiOutcome>
{
    public async Task<OpenApiOutcome> Handle(CreateOpenApiShipmentCommand cmd, CancellationToken ct)
    {
        var (key, body) = (cmd.Key, cmd.Body);
        var (failure, shape) = OpenApiShipmentRules.Check(body);
        if (failure is not null) return failure;

        // Dịch vụ theo danh mục hệ thống cũ (tên phải đúng chữ vì MaVanDon.Dich_Vu được proc in / CMS khớp theo chuỗi).
        var carriers = await catalog.GetAsync(ct);
        var carrierRow = carriers.FirstOrDefault(c => Same(c.Carrier, body.Service!.Carrier));
        var hubRow = carrierRow?.Hubs.FirstOrDefault(h => Same(h.Name, body.Service!.Hub));
        if (carrierRow is null || hubRow is null)
            return OpenApiOutcome.Fail(OpenApiResult.ServiceNotFound, "Không có dịch vụ / hub này — xem GET /services",
                new OpenApiFieldError(carrierRow is null ? "service.carrier" : "service.hub", "INVALID_VALUE", "Không có trong danh mục"));
        var (carrier, hub) = (carrierRow.Carrier, hubRow.Name);

        var countryCode = body.Receiver!.CountryCode!.Trim().ToUpperInvariant();
        var country = LegacyCountryLookup.Find(await LegacyCountryLookup.LoadAsync(db, ct), countryCode, null);
        if (country is null) return OpenApiOutcome.Invalid([new("receiver.countryCode", "INVALID_VALUE", "Không có trong danh mục nước — xem GET /countries")]);

        if (!shape!.IsDoc && HubCurrencyRule.For(carrier, hub) is { } currency
            && !string.Equals(currency, body.Invoice!.Currency?.Trim(), StringComparison.OrdinalIgnoreCase))
            return OpenApiOutcome.Fail(OpenApiResult.CurrencyMismatch, $"Hub {carrier}|{hub} chỉ nhận invoice bằng {currency}",
                new OpenApiFieldError("invoice.currency", "INVALID_VALUE", $"Phải là {currency}", currency));
        if (OpenApiRules.PostalCodeRequired(carrier, hub))
        {
            if (string.IsNullOrWhiteSpace(body.Receiver.PostalCode))
                return OpenApiOutcome.Invalid([new("receiver.postalCode", "REQUIRED", $"Bắt buộc với hub {hub}")]);
            if (countryCode == "AU" && !OpenApiShipmentRules.AuPostServed(body.Receiver.PostalCode))
                return OpenApiOutcome.Fail(OpenApiResult.PostcodeNotServed, $"Hub {hub} không giao tới mã bưu chính này",
                    new OpenApiFieldError("receiver.postalCode", "INVALID_VALUE", "Ngoài vùng phục vụ"));
        }
        var perPackage = !shape.IsDoc && PackageBills.Applies($"{carrier}|{hub}");
        if (perPackage && OpenApiShipmentRules.PackageNumbers(body, shape.Pieces) is { } packageFailure) return packageFailure;

        var profile = await customers.GetByIdAsync(key.CustomerId, ct);
        var shipper = OpenApiShipmentRules.Shipper(body.Shipper, profile);
        if (shipper is null)
            return OpenApiOutcome.Fail(OpenApiResult.ShipperProfileIncomplete,
                "Hồ sơ khách tại Việt An thiếu tên / điện thoại / địa chỉ — gửi kèm shipper hoặc báo CS cập nhật hồ sơ");
        if (!ShipperTaxIdRule.Valid(shipper.TaxId, profile?.TaxCode))
            return OpenApiOutcome.Invalid([new("shipper.taxId", "INVALID_FORMAT", ShipperTaxIdRule.Message)]);

        var payload = OpenApiShipmentRules.ToPayload(body, shape, carrier, hub, shipper, country.Name);
        // Lưới an toàn: cùng kiểm tra như nút In của portal — đủ ô bắt buộc thì mới lưu.
        if (PrintReadiness.Missing(payload) is { Count: > 0 } missing)
            return OpenApiOutcome.Invalid([.. missing.Select(m => new OpenApiFieldError("", "REQUIRED", m))]);

        var weights = OpenApiShipmentRules.Weights(body.Packages!, carrier, hub);
        var remote = OpenApiShipmentRules.RemoteArea(
            (await remoteAreas.FindAsync(countryCode, body.Receiver.PostalCode, body.Receiver.City, ct)).Select(r => (r.Carrier, r.Tier)), carrier);
        var hash = OpenApiShipmentRules.ContentHash(body);
        var reference = body.Reference!.Trim();
        var view = new View(reference, new OpenApiServiceRef(carrier, hub), shape.Pieces, weights, remote, shape.Warnings, perPackage);

        await using var _ = await OpenApiShipmentStore.LockAsync(odb, key, reference, ct);
        return key.IsTest
            ? await SandboxAsync(key, body with { Shipper = shipper }, hash, view, ct)
            : await LiveAsync(key, payload, hash, view, ct);
    }

    private sealed record View(string Reference, OpenApiServiceRef Service, int Pieces,
        (decimal Gross, decimal Volumetric, decimal Chargeable) Weights, string? Remote, IReadOnlyList<OpenApiFieldError> Warnings, bool PerPackage);

    private async Task<OpenApiOutcome> LiveAsync(OpenApiKey key, OrderPayload payload, byte[] hash, View view, CancellationToken ct)
    {
        var row = await odb.Shipments.Include(s => s.Bills).FirstOrDefaultAsync(s => s.ClientId == key.ClientId && s.Reference == view.Reference, ct);
        if (row is not null)
        {
            if (!row.ContentHash.AsSpan().SequenceEqual(hash))
                return Conflict(row.Bills.OrderBy(b => b.PackageNo).FirstOrDefault()?.BillCode ?? row.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            // Lần trước dừng giữa chừng (Status 9) → làm tiếp từ bước còn dở; đã xong → trả lại đơn cũ.
            if (row.Status != ApiShipment.Pending) return OpenApiOutcome.Ok(Dto(row, view, duplicated: true), shipmentId: row.Id);
        }
        else
        {
            row = new ApiShipment
            {
                ClientId = key.ClientId, Reference = view.Reference, ContentHash = hash, Status = ApiShipment.Pending,
                CredentialId = key.CredentialId, CreatedAt = clock.GetUtcNow().UtcDateTime
            };
            odb.Shipments.Add(row);
            await odb.SaveChangesAsync(ct);
        }

        if (row.MaVanDonId is null)
        {
            var saved = await sender.Send(new SaveDraftCommand(null, new DraftInput(DraftInput.StatusReady, null, null, null, null, view.Reference,
                null, null, JsonSerializer.SerializeToElement(payload, DraftOrders.Json))), ct);
            if (saved.IsFailure)
            {
                odb.Shipments.Remove(row);
                await odb.SaveChangesAsync(ct);
                return OpenApiShipmentStore.FromError(saved.Error);
            }
            row.MaVanDonId = int.Parse(saved.Value.Id, System.Globalization.CultureInfo.InvariantCulture);
            await odb.SaveChangesAsync(ct);
        }

        if (!key.IssueBill)
        {
            row.Status = ApiShipment.Draft;
            await odb.SaveChangesAsync(ct);
            return OpenApiOutcome.Ok(Dto(row, view, duplicated: false), view.Warnings, row.Id);
        }

        var expected = view.PerPackage ? view.Pieces : 1;
        var bills = await OpenApiShipmentStore.IssuedBillsAsync(db, key.CustomerId, row.MaVanDonId.Value, view.Reference, expected, ct);
        if (bills.Count == 0)
        {
            var printed = await sender.Send(new PrintDraftCommand(row.MaVanDonId.Value), ct);
            if (printed.IsFailure)
            {
                // In không được (hiếm — đã kiểm tra trước): bỏ nháp vừa lưu, trả reference lại cho khách sửa và gửi lại.
                await sender.Send(new DeleteDraftCommand(row.MaVanDonId.Value), ct);
                odb.Shipments.Remove(row);
                await odb.SaveChangesAsync(ct);
                return OpenApiShipmentStore.FromError(printed.Error);
            }
            bills = await OpenApiShipmentStore.IssuedBillsAsync(db, key.CustomerId, row.MaVanDonId.Value, view.Reference, expected, ct);
        }
        row.Bills = [.. bills.Select((b, i) => new ApiShipmentBill { PackageNo = (short)(i + 1), BillCode = b.Bill, MaVanDonId = b.Id })];
        row.Status = ApiShipment.Issued;
        row.IssuedAt = clock.GetUtcNow().UtcDateTime;
        await odb.SaveChangesAsync(ct);
        return OpenApiOutcome.Ok(Dto(row, view, duplicated: false), view.Warnings, row.Id);
    }

    private async Task<OpenApiOutcome> SandboxAsync(OpenApiKey key, OpenApiShipmentRequest body, byte[] hash, View view, CancellationToken ct)
    {
        var row = await odb.SandboxShipments.FirstOrDefaultAsync(s => s.ClientId == key.ClientId && s.Reference == view.Reference, ct);
        if (row is not null)
        {
            if (!row.ContentHash.AsSpan().SequenceEqual(hash)) return Conflict(row.Status == ApiShipment.Draft ? row.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) : row.BillCode);
            return OpenApiOutcome.Ok(SandboxDto(row, view, duplicated: true));
        }
        row = new ApiSandboxShipment
        {
            ClientId = key.ClientId, Reference = view.Reference, ContentHash = hash, Pieces = (short)view.Pieces,
            Status = key.IssueBill ? ApiShipment.Issued : ApiShipment.Draft, Payload = OpenApiShipmentStore.Compress(body),
            CreatedAt = clock.GetUtcNow().UtcDateTime
        };
        odb.SandboxShipments.Add(row);
        await odb.SaveChangesAsync(ct);
        return OpenApiOutcome.Ok(SandboxDto(row, view, duplicated: false), view.Warnings);
    }

    private static OpenApiOutcome Conflict(string holder) =>
        OpenApiOutcome.Fail(OpenApiResult.ReferenceConflict, "reference đã dùng cho một đơn khác nội dung — dùng reference mới",
            new OpenApiFieldError("reference", "INVALID_VALUE", "Đã dùng", holder));

    private OpenApiShipmentDto Dto(ApiShipment row, View view, bool duplicated) =>
        Build(row.Id, row.Status, [.. row.Bills.OrderBy(b => b.PackageNo).Select(b => b.BillCode)], duplicated, view, row.CreatedAt);

    private OpenApiShipmentDto SandboxDto(ApiSandboxShipment row, View view, bool duplicated) =>
        Build(row.Id, row.Status, OpenApiShipmentStore.SandboxBills(row, view.PerPackage), duplicated, view, row.CreatedAt);

    private OpenApiShipmentDto Build(int id, byte status, IReadOnlyList<string> bills, bool duplicated, View view, DateTime createdAt) =>
        new(id, view.Reference, OpenApiShipmentStore.StatusText(status), bills.FirstOrDefault(), bills, duplicated, view.Service, view.Pieces,
            view.Weights.Gross, view.Weights.Volumetric, view.Weights.Chargeable, view.Remote,
            bills.Count > 0 ? $"{company.Value.PortalUrl.TrimEnd('/')}/tracking/{bills[0]}" : null, OpenApiShipmentStore.Iso(createdAt));

    private static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
