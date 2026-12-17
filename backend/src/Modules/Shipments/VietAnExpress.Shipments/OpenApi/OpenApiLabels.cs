using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Body POST /open/v1/labels (OPEN_API.md 6.8).</summary>
internal sealed record OpenApiLabelRequest(List<string>? BillCodes, List<string>? Types);

/// <summary>Nội dung link nhãn: khách, khóa thử hay thật, bill, loại chứng từ, hạn (Unix giây).</summary>
internal sealed record OpenApiLabelTicket(int ClientId, int CustomerId, string Account, bool Test, string[] Bills, string[] Docs, long Expires);

/// <summary>Token link nhãn = base64url(JSON) + "." + base64url(HMAC) — không lưu database; hết hạn sau 30 phút.</summary>
internal static class OpenApiLabelToken
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>Loại chứng từ của API → doc của trang in portal (<see cref="PrintDocs"/>).</summary>
    public static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["BILL_A4"] = PrintDocs.BillA4, ["BILL_A4_COPY23"] = PrintDocs.BillA4NoShipperCopy, ["BILL_A4_COPY23_ONLY"] = PrintDocs.BillA4SlipsOnly,
        ["LABEL_A6"] = PrintDocs.LabelA6, ["INVOICE"] = PrintDocs.Invoice, ["CVCK"] = PrintDocs.Cvck
    };

    public static string Create(OpenApiSecrets secrets, OpenApiLabelTicket ticket)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(ticket, OpenApiJson.Options);
        return B64(body) + "." + B64(secrets.Mac(body));
    }

    /// <summary>Token đúng chữ ký và còn hạn → ticket; sai / hết hạn → null.</summary>
    public static OpenApiLabelTicket? Read(OpenApiSecrets secrets, string? token, DateTimeOffset now)
    {
        if (!secrets.Enabled || token?.Split('.') is not [var body64, var mac64]) return null;
        try
        {
            var body = FromB64(body64);
            if (!CryptographicOperations.FixedTimeEquals(secrets.Mac(body), FromB64(mac64))) return null;
            var ticket = JsonSerializer.Deserialize<OpenApiLabelTicket>(body, OpenApiJson.Options);
            return ticket is not null && ticket.Expires > now.ToUnixTimeSeconds() ? ticket : null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException) { return null; }
    }

    private static string B64(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromB64(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

/// <summary>POST /open/v1/labels: kiểm tra bill thuộc tài khoản, đã cấp bill → link trang in có hạn.</summary>
internal sealed record CreateOpenApiLabelsCommand(OpenApiKey Key, OpenApiLabelRequest Body, string BaseUrl) : IRequest<OpenApiOutcome>;

internal sealed class CreateOpenApiLabelsHandler(OpenApiDbContext odb, ShipmentsDbContext db, OpenApiSecrets secrets, TimeProvider clock)
    : IRequestHandler<CreateOpenApiLabelsCommand, OpenApiOutcome>
{
    public const int MaxBills = 100;

    public async Task<OpenApiOutcome> Handle(CreateOpenApiLabelsCommand cmd, CancellationToken ct)
    {
        var bills = (cmd.Body.BillCodes ?? []).Select(b => b?.Trim() ?? "").Where(b => b.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var types = (cmd.Body.Types ?? []).Select(t => t?.Trim() ?? "").Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var errors = new List<OpenApiFieldError>();
        if (bills.Count == 0) errors.Add(new("billCodes", "REQUIRED", "Bắt buộc"));
        else if (bills.Count > MaxBills) errors.Add(new("billCodes", "INVALID_VALUE", $"Tối đa {MaxBills} bill / request"));
        if (types.Count == 0) errors.Add(new("types", "REQUIRED", "Bắt buộc"));
        errors.AddRange(types.Where(t => !OpenApiLabelToken.Types.ContainsKey(t))
            .Select(t => new OpenApiFieldError("types", "INVALID_VALUE", $"{t}: dùng {string.Join(" | ", OpenApiLabelToken.Types.Keys)}")));
        if (errors.Count > 0) return OpenApiOutcome.Invalid(errors);

        // Bill → (đã hủy, là chứng từ). Không thuộc tài khoản → NOT_FOUND cả request (khách gửi nhầm số).
        var found = cmd.Key.IsTest ? await SandboxAsync(cmd.Key, bills, ct) : await LiveAsync(cmd.Key, bills, ct);
        var missing = bills.Where(b => !found.ContainsKey(b)).ToList();
        if (missing.Count > 0)
            return OpenApiOutcome.Fail(OpenApiResult.NotFound, "Có bill không thuộc tài khoản hoặc chưa cấp bill",
                [.. missing.Select(b => new OpenApiFieldError("billCodes", "INVALID_VALUE", b))]);

        var skipped = new List<object>();
        foreach (var bill in bills)
        {
            var (cancelled, document) = found[bill];
            if (cancelled) skipped.Add(new { billCode = bill, type = "*", reason = "Đơn đã hủy" });
            else if (document && types.Contains("INVOICE", StringComparer.OrdinalIgnoreCase))
                skipped.Add(new { billCode = bill, type = "INVOICE", reason = "Đơn chứng từ không có invoice" });
        }
        var printable = bills.Where(b => !found[b].Cancelled).ToArray();
        if (printable.Length == 0) return OpenApiOutcome.Fail(OpenApiResult.AlreadyCancelled, "Mọi bill đã hủy — không còn gì để in");

        var expires = clock.GetUtcNow().Add(OpenApiLabelToken.Lifetime);
        var token = OpenApiLabelToken.Create(secrets, new OpenApiLabelTicket(cmd.Key.ClientId, cmd.Key.CustomerId, cmd.Key.Account, cmd.Key.IsTest,
            printable, [.. types.Select(t => OpenApiLabelToken.Types[t])], expires.ToUnixTimeSeconds()));
        return OpenApiOutcome.Ok(new { url = $"{cmd.BaseUrl}/open/v1/labels/view/{token}", expiresAt = OpenApiRules.Iso(expires), skipped });
    }

    private async Task<Dictionary<string, (bool Cancelled, bool Document)>> LiveAsync(OpenApiKey key, List<string> bills, CancellationToken ct)
    {
        var rows = await odb.ShipmentBills.AsNoTracking()
            .Where(b => bills.Contains(b.BillCode))
            .Join(odb.Shipments.Where(s => s.ClientId == key.ClientId), b => b.ShipmentId, s => s.Id, (b, s) => new { b.BillCode, b.MaVanDonId })
            .ToListAsync(ct);
        var ids = rows.Select(r => (long)r.MaVanDonId).ToList();
        var orders = await db.LegacyOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => ids.Contains(o.Id) && o.CustomerId == key.CustomerId)
            .Select(o => new { o.Id, o.Status, o.GoodsName }).ToListAsync(ct);
        return rows.Join(orders, r => (long)r.MaVanDonId, o => o.Id, (r, o) => (r.BillCode, Value: (o.Status == LegacyOrder.DeletedStatus, Orders.LegacyOrderView.IsDocument(o.GoodsName))))
            .ToDictionary(x => x.BillCode, x => x.Value, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<Dictionary<string, (bool Cancelled, bool Document)>> SandboxAsync(OpenApiKey key, List<string> bills, CancellationToken ct)
    {
        var codes = bills.Select(b => b.Split('-', 2)[0]).Distinct().ToList();
        var rows = await odb.SandboxShipments.AsNoTracking()
            .Where(s => s.ClientId == key.ClientId && codes.Contains(s.BillCode) && s.Status != ApiShipment.Draft).ToListAsync(ct);
        var result = new Dictionary<string, (bool, bool)>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (OpenApiShipmentStore.Decompress(row.Payload) is not { } body) continue;
            var perPackage = PackageBills.Applies($"{body.Service?.Carrier}|{body.Service?.Hub}");
            foreach (var bill in OpenApiShipmentStore.SandboxBills(row, perPackage).Where(b => bills.Contains(b, StringComparer.OrdinalIgnoreCase)))
                result[bill] = (row.Status == ApiShipment.Cancelled, string.Equals(body.ShipmentType, "DOC", StringComparison.OrdinalIgnoreCase));
        }
        return result;
    }
}

/// <summary>
/// GET /open/v1/labels/view/{token} — không cần chữ ký (token đã ký). Khóa thật: chạy đúng trang in của portal (<see cref="PrintOrdersQuery"/>)
/// dưới danh tính khách của token; khóa thử: dựng đơn từ dữ liệu đã lưu, in đè chữ TEST.
/// </summary>
internal sealed record RenderOpenApiLabelsQuery(OpenApiLabelTicket Ticket) : IRequest<string?>;

internal sealed class RenderOpenApiLabelsHandler(
    ISender sender, OpenApiDbContext odb, ShipmentsDbContext db, ICustomersApi customers, IOptions<CompanyInfo> company, TimeProvider clock)
    : IRequestHandler<RenderOpenApiLabelsQuery, string?>
{
    /// <summary>Không dùng dấu ngoặc kép / &amp;: chèn được cả vào trang trong srcdoc của trang gộp.</summary>
    private const string TestMark =
        "<div style='position:fixed;inset:0;display:flex;align-items:center;justify-content:center;pointer-events:none;z-index:99999;" +
        "font:700 140px sans-serif;color:rgba(220,0,0,.2);transform:rotate(-30deg)'>TEST</div>";

    public async Task<string?> Handle(RenderOpenApiLabelsQuery q, CancellationToken ct)
    {
        var t = q.Ticket;
        if (!t.Test)
        {
            var printed = await sender.Send(new PrintOrdersQuery(t.Bills, string.Join(",", t.Docs)), ct);
            return printed.IsSuccess ? printed.Value : null;
        }

        var codes = t.Bills.Select(b => b.Split('-', 2)[0]).Distinct().ToList();
        var rows = await odb.SandboxShipments.AsNoTracking().Where(s => s.ClientId == t.ClientId && codes.Contains(s.BillCode)).ToListAsync(ct);
        var profile = await customers.GetByIdAsync(t.CustomerId, ct);
        var customer = new LegacyCustomerRef(t.CustomerId, profile?.CompanyName ?? "", profile?.ContactName, profile?.Phone, profile?.Email);
        var countries = await LegacyCountryLookup.LoadAsync(db, ct);
        var today = VietnamTime.ToVietnam(clock.GetUtcNow()).Date;
        var models = new List<OrderPrintModel>();
        foreach (var code in codes)
        {
            if (rows.FirstOrDefault(r => r.BillCode == code) is not { } row || OpenApiShipmentStore.Decompress(row.Payload) is not { } body) continue;
            var (_, shape) = OpenApiShipmentRules.Check(body);
            if (shape is null || body.Shipper is null) continue;
            var country = LegacyCountryLookup.Find(countries, body.Receiver?.CountryCode, null);
            var carrier = body.Service!.Carrier!.Trim();
            var hub = body.Service.Hub!.Trim();
            var payload = OpenApiShipmentRules.ToPayload(body, shape, carrier, hub, body.Shipper, country?.Name ?? body.Receiver!.CountryCode!);
            var order = LegacyOrderFactory.FromPayload(payload, customer, 0, today, country?.Id, country?.Name);
            order.CreateDate = VietnamTime.ToVietnam(new DateTimeOffset(DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc))).DateTime;
            var packages = LegacyOrderFactory.PackageLines(payload, 0);
            var items = LegacyOrderFactory.InvoiceLines(payload, 0);
            var bills = OpenApiShipmentStore.SandboxBills(row, PackageBills.Applies($"{carrier}|{hub}"));
            var destination = LegacyCountryLookup.CodeOf(countries, order.ConsigneeCountryId, order.ConsigneeCountry);
            if (bills.Count > 1)
            {
                var split = PackageBills.Split(packages, items);
                for (var i = 0; i < split.Count; i++)
                {
                    if (!t.Bills.Contains(bills[i], StringComparer.OrdinalIgnoreCase)) continue;
                    var copy = LegacyOrderFactory.FromPayload(payload, customer, 0, today, country?.Id, country?.Name);
                    copy.CreateDate = order.CreateDate;
                    PackageBills.Apply(copy, split[i], i, split.Count);
                    models.Add(new OrderPrintModel(copy, [.. split[i].Items.Select(LegacyOrderLinesReader.ToPrint)], [LegacyOrderLinesReader.ToPrint(split[i].Package)])
                        { BillOverride = bills[i], DestinationCode = destination });
                }
            }
            else
                models.Add(new OrderPrintModel(order, [.. items.Select(LegacyOrderLinesReader.ToPrint)], [.. packages.Select(LegacyOrderLinesReader.ToPrint)])
                    { BillOverride = bills[0], DestinationCode = destination });
        }
        if (models.Count == 0) return null;
        var html = OrderDocumentRenderer.RenderMany(t.Docs, models, company.Value, VietnamTime.Now(clock));
        return html.Replace("</body>", TestMark + "</body>", StringComparison.Ordinal);
    }
}
