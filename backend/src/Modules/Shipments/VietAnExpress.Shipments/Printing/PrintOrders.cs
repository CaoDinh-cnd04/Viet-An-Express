using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Printing;

// ---------- In chứng từ (bill A4, invoice, CVCK, nhãn A6) ----------

/// <summary>Trả trang HTML sẵn để in cho 1 hoặc nhiều đơn (≤ <see cref="MaxBills"/>).</summary>
/// <param name="Duty">Hình thức chịu thuế (DDU / DDP) khách chọn lúc tạo đơn — chỉ in lên invoice, không lưu; giá trị khác → bỏ qua.</param>
internal sealed record PrintOrdersQuery(IReadOnlyList<string> Bills, string Doc, string? Duty = null, bool Managed = false) : IRequest<Result<string>>
{
    public const int MaxBills = 100;

    public static readonly IReadOnlySet<string> DutyTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "DDU", "DDP" };
}

internal sealed class PrintOrdersHandler(
    ShipmentsDbContext db, OrderAccess access, IOptions<CompanyInfo> company, TimeProvider clock, ICustomersApi customers, IShippingMarkLogos logos,
    ICmsAssignedBills cmsBills)
    : IRequestHandler<PrintOrdersQuery, Result<string>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> Handle(PrintOrdersQuery q, CancellationToken ct)
    {
        var bills = q.Bills.Select(b => b.Trim()).Where(b => b.Length > 0).Distinct().ToList();
        var numbers = bills
            .Select(VaBillCode.Number)
            .OfType<long>()
            .ToList();

        var scope = await access.ScopeAsync(q.Managed, ct);
        var orders = await access.WithinHistory(access.Apply(db.LegacyOrders.AsNoTracking(), scope), scope)
            .Where(o => (o.OrderNumber != null && numbers.Contains(o.OrderNumber.Value)) || (o.BillConnect != null && bills.Contains(o.BillConnect)))
            .ToListAsync(ct);
        if (orders.Count == 0) return OrderErrors.NotFound(string.Join(", ", bills));

        // Kiện / dòng hàng từ 2 bảng chi tiết dùng chung với hệ thống cũ.
        var lines = await LegacyOrderLinesReader.LoadAsync(db, orders, ct);
        // Mã nước đến trên nhãn / shipping mark tra dbo.Countries (tên bảng cũ như "Korea, South" không đoán được).
        var countries = await LegacyCountryLookup.LoadAsync(db, ct);
        // Mã dịch vụ dưới số bill: đúng câu SQL của proc in bill cũ (Dich_Vu LIKE nhóm|hub → TBaseCode.Option2).
        var serviceCodes = await LegacyServiceCodeReader.LoadAsync(db, orders, ct);
        // NV kinh doanh: nhân viên phụ trách khách tại lúc in, như proc in bill cũ.
        long[] customerIds = [.. orders.Select(o => o.CustomerId).OfType<long>().Distinct()];
        var salesNames = await customers.GetSalesNamesAsync(customerIds, ct);
        var newCustomers = (await customers.GetByIdsAsync(customerIds, ct))
            .Where(c => c.NeedsInfo && !SalesBookingAccount.Is(c.CompanyName)).Select(c => c.Id).ToHashSet();
        // Ô "Khách mới" theo nhãn của CMS: mất khi CS điền đủ hồ sơ, hoặc gán bill sang khách đã đủ hồ sơ (04/12/2026);
        // người gửi là tài khoản book bill "===" của sale thì là khách cũ (10/12/2026).
        bool OfNewCustomer(LegacyOrder o) => o.CustomerId is { } id && newCustomers.Contains(id) && !SalesBookingAccount.Is(o.SenderName);
        var cmsCustomers = await cmsBills.CustomerIdsAsync([.. orders.Where(OfNewCustomer).Select(o => o.OrderNumber).OfType<long>()], ct);
        HashSet<long> completed = cmsCustomers.Count == 0 ? []
            : [.. (await customers.GetByIdsAsync([.. cmsCustomers.Values], ct)).Where(c => !c.NeedsInfo).Select(c => c.Id)];
        bool Completed(LegacyOrder o) => o.OrderNumber is { } n && cmsCustomers.TryGetValue(n, out var id) && completed.Contains(id);
        CustomerSalesName? Sale(LegacyOrder o) => o.CustomerId is { } id ? salesNames.GetValueOrDefault(id) : null;
        // Logo riêng của khách chỉ cần cho chứng từ có shipping mark.
        var docs = PrintDocs.Parse(q.Doc);
        var markLogos = docs.Contains(PrintDocs.LabelA6)
            ? await logos.GetDataUrisAsync(customerIds, ct)
            : new Dictionary<long, string>();
        // Giữ đúng thứ tự khách chọn.
        var models = bills
            .Select(b => orders.FirstOrDefault(o => LegacyOrderView.BillOf(o) == b || (o.OrderNumber is { } n && VaBillCode.Number(b) == n) || o.BillConnect == b))
            .OfType<LegacyOrder>()
            .DistinctBy(o => o.Id)
            .Select(o => (lines.TryGetValue(o.Id, out var l) ? new OrderPrintModel(o, l.Items, l.Packages) : new OrderPrintModel(o, []))
                with
                {
                    DestinationCode = LegacyCountryLookup.CodeOf(countries, o.ConsigneeCountryId, o.ConsigneeCountry),
                    ServiceCode = serviceCodes.GetValueOrDefault(o.Id),
                    SalesName = Sale(o)?.FullName,
                    SalesShortName = Sale(o)?.LastName,
                    NewCustomer = OfNewCustomer(o) && !Completed(o),
                    ShippingMarkLogo = o.CustomerId is { } customerId ? markLogos.GetValueOrDefault(customerId) : null
                })
            .ToList();

        // Hình thức chịu thuế không có cột trong MaVanDon: chỉ in khi lệnh in (lúc tạo đơn) gửi kèm.
        var duty = q.Duty?.Trim() is { } d && PrintOrdersQuery.DutyTerms.Contains(d) ? d.ToUpperInvariant() : null;
        if (duty is not null) models = models.Select(m => m with { DutyTerms = duty }).ToList();

        var now = VietnamTime.Now(clock);
        return OrderDocumentRenderer.RenderMany(docs, models, company.Value, now);
    }

}
