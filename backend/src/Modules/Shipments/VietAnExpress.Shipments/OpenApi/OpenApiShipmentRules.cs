using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Đơn đã kiểm tra xong cấu trúc: <see cref="IsDoc"/> sau khi đổi DOC &gt; 2 kg sang PACK.</summary>
internal sealed record OpenApiShipmentShape(bool IsDoc, int Pieces, IReadOnlyList<OpenApiFieldError> Warnings);

/// <summary>Kiểm tra body tạo đơn (OPEN_API.md 6.5), đổi sang dữ liệu form tạo đơn, tính cân, mã nội dung. Hàm thuần — có test.</summary>
internal static partial class OpenApiShipmentRules
{
    public const int MaxPackages = 50, MaxItems = 50;
    private static readonly string[] Currencies = ["USD", "SGD", "EUR", "GBP", "AUD"];
    private static readonly string[] ExportTypes = ["GIFT", "SAMPLE", "OTHER"];
    private static readonly string[] PackageTypes = ["CARTON", "BAG", "PALLET", "WOODEN_CASE"];
    /// <summary>Đơn vị đếm được — số lượng phải là số nguyên (8.3).</summary>
    private static readonly string[] CountUnits = ["PCS", "SETS", "BOX", "BAG", "PAIRS", "ROLLS"];

    /// <summary>Lỗi cấu trúc (VALIDATION_ERROR) hoặc lỗi nghiệp vụ không cần danh mục (INVOICE_REQUIRED); null + shape = đạt.</summary>
    public static (OpenApiOutcome? Failure, OpenApiShipmentShape? Shape) Check(OpenApiShipmentRequest r)
    {
        var e = new List<OpenApiFieldError>();
        var warnings = new List<OpenApiFieldError>();

        Text(e, "reference", r.Reference, 50, required: true);
        if (r.Service is null) Required(e, "service");
        else
        {
            Text(e, "service.carrier", r.Service.Carrier, 100, required: true);
            Text(e, "service.hub", r.Service.Hub, 100, required: true);
        }
        var type = r.ShipmentType?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(type)) Required(e, "shipmentType");
        else if (type is not ("DOC" or "PACK")) e.Add(new("shipmentType", "INVALID_VALUE", "DOC hoặc PACK"));
        Text(e, "description", r.Description, 150, required: true);

        if (r.Shipper is { } s)
        {
            Text(e, "shipper.company", s.Company, 250, required: true);
            Text(e, "shipper.contact", s.Contact, 100, required: true);
            Text(e, "shipper.phone", s.Phone, 50, required: true);
            Text(e, "shipper.email", s.Email, 150);
            Text(e, "shipper.address", s.Address, 500, required: true);
            Text(e, "shipper.taxId", s.TaxId, 100);
            Text(e, "shipper.originalShipper", s.OriginalShipper, 150);
        }

        if (r.Receiver is not { } rc) Required(e, "receiver");
        else
        {
            var country = rc.CountryCode?.Trim().ToUpperInvariant() ?? "";
            if (country.Length == 0) Required(e, "receiver.countryCode");
            else if (!IsoCountry().IsMatch(country)) e.Add(new("receiver.countryCode", "INVALID_FORMAT", "Mã nước ISO 3166-1 alpha-2, ví dụ US"));
            Text(e, "receiver.company", rc.Company, 250, required: true);
            Text(e, "receiver.contact", rc.Contact, 100, required: true);
            Text(e, "receiver.phone", rc.Phone, 50, required: true);
            Text(e, "receiver.email", rc.Email, 150);
            Text(e, "receiver.taxId", rc.TaxId, 100);
            Text(e, "receiver.postalCode", rc.PostalCode, 50);
            Text(e, "receiver.city", rc.City, 50, required: true);
            Text(e, "receiver.state", rc.State, 50, required: ReceiverStateRule.Countries.Contains(country));
            Text(e, "receiver.address1", rc.Address1, 30, required: true);
            Text(e, "receiver.address2", rc.Address2, 30, required: true);
            Text(e, "receiver.address3", rc.Address3, 250);
            var eu = EuCountries.IsEuCountry(country);
            if (Has(rc.IossNo))
            {
                if (!eu) e.Add(new("receiver.iossNo", "NOT_ALLOWED", "Chỉ dùng cho nước EU"));
                else if (!Ioss().IsMatch(rc.IossNo!.Trim())) e.Add(new("receiver.iossNo", "INVALID_FORMAT", "IM + 10 chữ số"));
            }
            if (Has(rc.EoriNo))
            {
                if (!eu) e.Add(new("receiver.eoriNo", "NOT_ALLOWED", "Chỉ dùng cho nước EU"));
                else if (!Eori().IsMatch(rc.EoriNo!.Trim())) e.Add(new("receiver.eoriNo", "INVALID_FORMAT", "2 chữ cái + tối đa 15 ký tự chữ / số"));
            }
        }

        var packages = r.Packages ?? [];
        if (packages.Count == 0) Required(e, "packages");
        else if (packages.Count > MaxPackages) e.Add(new("packages", "INVALID_VALUE", $"Tối đa {MaxPackages} dòng"));
        var totalWeight = 0m;
        var pieces = 0;
        for (var i = 0; i < packages.Count && packages.Count <= MaxPackages; i++)
        {
            var p = packages[i];
            var path = $"packages[{i}]";
            if (p is null) { Required(e, path); continue; }
            if (p.Quantity is null) Required(e, path + ".quantity");
            else if (p.Quantity < 1) e.Add(new(path + ".quantity", "MUST_BE_POSITIVE", "Tối thiểu 1"));
            else pieces += p.Quantity.Value;
            Positive(e, path + ".weightKg", p.WeightKg, required: true, decimals: 2);
            if (p.Quantity > 0 && p.WeightKg > 0) totalWeight += p.Quantity.Value * p.WeightKg.Value;
            if (Has(p.PackageType) && !PackageTypes.Contains(p.PackageType!.Trim().ToUpperInvariant()))
                e.Add(new(path + ".packageType", "INVALID_VALUE", string.Join(" | ", PackageTypes)));
        }

        // DOC > 2 kg: hãng không nhận chứng từ → tự chuyển hàng hóa (như form tạo đơn), cần đủ kích thước + invoice.
        var isDoc = type == "DOC";
        if (isDoc && totalWeight > ShippingRules.DocumentMaxWeightKg)
        {
            isDoc = false;
            warnings.Add(new("shipmentType", "CONVERTED_TO_PACK", "Chứng từ nặng hơn 2 kg đã chuyển thành hàng hóa (PACK)"));
        }
        if (!isDoc)
        {
            for (var i = 0; i < packages.Count && packages.Count <= MaxPackages; i++)
            {
                if (packages[i] is not { } p) continue;
                Positive(e, $"packages[{i}].lengthCm", p.LengthCm, required: true);
                Positive(e, $"packages[{i}].widthCm", p.WidthCm, required: true);
                Positive(e, $"packages[{i}].heightCm", p.HeightCm, required: true);
            }
        }

        if (!isDoc && r.Invoice is { } inv)
        {
            var currency = inv.Currency?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(currency)) Required(e, "invoice.currency");
            else if (!Currencies.Contains(currency)) e.Add(new("invoice.currency", "INVALID_VALUE", string.Join(" | ", Currencies)));
            var export = inv.ExportType?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(export)) Required(e, "invoice.exportType");
            else if (!ExportTypes.Contains(export)) e.Add(new("invoice.exportType", "INVALID_VALUE", string.Join(" | ", ExportTypes)));
            Text(e, "invoice.exportReason", inv.ExportReason, 100, required: export == "OTHER");
            if (inv.ShippingFee < 0) e.Add(new("invoice.shippingFee", "INVALID_VALUE", "Không được âm"));
            var items = inv.Items ?? [];
            if (items.Count > MaxItems) e.Add(new("invoice.items", "INVALID_VALUE", $"Tối đa {MaxItems} dòng"));
            for (var i = 0; i < items.Count && items.Count <= MaxItems; i++)
            {
                var it = items[i];
                var path = $"invoice.items[{i}]";
                if (it is null) { Required(e, path); continue; }
                Text(e, path + ".descriptionEn", it.DescriptionEn, 170, required: true);
                Text(e, path + ".descriptionVi", it.DescriptionVi, 170);
                Text(e, path + ".manufacturer", it.Manufacturer, 300);
                if (Has(it.OriginCountry) && !IsoCountry().IsMatch(it.OriginCountry!.Trim().ToUpperInvariant()))
                    e.Add(new(path + ".originCountry", "INVALID_FORMAT", "Mã nước ISO 2 chữ"));
                if (Has(it.HsCode) && !HsCode().IsMatch(it.HsCode!.Trim())) e.Add(new(path + ".hsCode", "INVALID_FORMAT", "6, 8 hoặc 10 chữ số"));
                Text(e, path + ".unit", it.Unit, 20);
                var unit = Has(it.Unit) ? it.Unit!.Trim().ToUpperInvariant() : "PCS";
                if (Positive(e, path + ".quantity", it.Quantity, required: true) && CountUnits.Contains(unit) && it.Quantity % 1 != 0)
                    e.Add(new(path + ".quantity", "INVALID_FORMAT", $"Số nguyên với đơn vị {unit}"));
                Positive(e, path + ".unitPrice", it.UnitPrice, required: true, decimals: 2);
                if (it.PackageNo is { } no && (no < 1 || no > Math.Max(1, pieces)))
                    e.Add(new(path + ".packageNo", "INVALID_VALUE", $"Từ 1 đến {Math.Max(1, pieces)}"));
            }
        }

        if (e.Count > 0) return (OpenApiOutcome.Invalid(e), null);
        if (!isDoc && (r.Invoice?.Items ?? []).Count == 0)
            return (OpenApiOutcome.Fail(OpenApiResult.InvoiceRequired, "Hàng hóa (PACK) bắt buộc khai invoice",
                new OpenApiFieldError("invoice.items", "REQUIRED", "Bắt buộc với hàng hóa")), null);
        return (null, new OpenApiShipmentShape(isDoc, pieces, warnings));
    }

    /// <summary>Hub mỗi kiện 1 bill (N &gt; 1 kiện): mọi dòng invoice có packageNo và kiện nào cũng có mặt hàng.</summary>
    public static OpenApiOutcome? PackageNumbers(OpenApiShipmentRequest r, int pieces)
    {
        if (pieces <= 1) return null;
        var items = r.Invoice?.Items ?? [];
        var missing = items.Select((it, i) => (it, i)).Where(x => x.it!.PackageNo is null)
            .Select(x => new OpenApiFieldError($"invoice.items[{x.i}].packageNo", "REQUIRED", "Hub mỗi kiện 1 bill — ghi mặt hàng thuộc kiện thứ mấy")).ToList();
        var empty = Enumerable.Range(1, pieces).Except(items.Where(it => it!.PackageNo is not null).Select(it => it!.PackageNo!.Value)).ToList();
        if (missing.Count == 0 && empty.Count == 0) return null;
        if (empty.Count > 0)
            missing.Add(new OpenApiFieldError("invoice.items", "INVALID_VALUE", $"Kiện chưa có mặt hàng: {string.Join(", ", empty)}"));
        return OpenApiOutcome.Fail(OpenApiResult.PackageNoRequired, "Hub mỗi kiện 1 bill — mỗi kiện cần invoice riêng", [.. missing]);
    }

    /// <summary>Người gửi: theo body, không gửi thì theo hồ sơ khách; hồ sơ thiếu tên / điện thoại / địa chỉ → null.</summary>
    public static OpenApiShipper? Shipper(OpenApiShipper? body, CustomerSummary? profile)
    {
        if (body is not null) return body;
        if (profile is null || !Has(profile.CompanyName) || !Has(profile.Phone) || !Has(profile.Address)) return null;
        return new OpenApiShipper
        {
            Company = profile.CompanyName, Contact = Has(profile.ContactName) ? profile.ContactName : profile.CompanyName,
            Phone = profile.Phone, Email = profile.Email, Address = profile.Address, TaxId = profile.TaxCode
        };
    }

    /// <summary>Dữ liệu form tạo đơn (để chạy chung luồng lưu nháp / in bill của portal).</summary>
    public static OrderPayload ToPayload(OpenApiShipmentRequest r, OpenApiShipmentShape shape, string carrier, string hub,
        OpenApiShipper shipper, string countryName)
    {
        var rc = r.Receiver!;
        var packages = r.Packages!;
        var gross = packages.Sum(p => p.Quantity!.Value * p.WeightKg!.Value);
        var invoice = r.Invoice;
        var export = invoice?.ExportType?.Trim().ToUpperInvariant() ?? "";
        return new OrderPayload
        {
            Shipper = new()
            {
                Company = T(shipper.Company), Contact = T(shipper.Contact), Tel = T(shipper.Phone), Email = T(shipper.Email),
                Address = T(shipper.Address), TaxId = T(shipper.TaxId), OriginalShipper = T(shipper.OriginalShipper), Country = "Vietnam"
            },
            Service = new() { Carrier = carrier, Hub = $"{carrier} - {hub}", Reference = T(r.Reference) },
            Shipment = new() { Type = shape.IsDoc ? "DOC" : "PACK", Pieces = N(shape.Pieces), GrossWeight = N(gross) },
            Receiver = new()
            {
                CountryCode = T(rc.CountryCode).ToUpperInvariant(), Country = countryName, City = T(rc.City), Company = T(rc.Company),
                Contact = T(rc.Contact), Tel = T(rc.Phone), TaxId = T(rc.TaxId), Email = T(rc.Email), Postal = T(rc.PostalCode),
                State = T(rc.State), Addr1 = T(rc.Address1), Addr2 = T(rc.Address2), Addr3 = T(rc.Address3),
                IossNo = T(rc.IossNo).ToUpperInvariant(), EoriNo = T(rc.EoriNo).ToUpperInvariant()
            },
            Goods = shape.IsDoc ? new() { DocContent = T(r.Description) } : new() { Description = T(r.Description) },
            Packages = shape.IsDoc ? [] : [.. packages.Select(p => new OrderPayload.PackagePart
            {
                Type = (Has(p.PackageType) ? p.PackageType!.Trim().ToUpperInvariant() : LegacyOrderFactory.DefaultPackType).Replace('_', ' '),
                Qty = N(p.Quantity), Length = N(p.LengthCm), Width = N(p.WidthCm), Height = N(p.HeightCm), Weight = N(p.WeightKg)
            })],
            Invoice = shape.IsDoc || invoice is null ? new() : new()
            {
                ExportType = export == "OTHER" ? T(invoice.ExportReason) : export,
                Currency = T(invoice.Currency).ToUpperInvariant(),
                ShippingFee = invoice.ShippingFee > 0 ? N(invoice.ShippingFee) : "",
                Items = [.. (invoice.Items ?? []).Select(it => new OrderPayload.InvoiceItemPart
                {
                    DescEn = T(it!.DescriptionEn), DescVi = Has(it.DescriptionVi) ? T(it.DescriptionVi) : T(it.DescriptionEn),
                    Manufacturer = T(it.Manufacturer), Origin = Has(it.OriginCountry) ? T(it.OriginCountry).ToUpperInvariant() : "VN",
                    Hs = T(it.HsCode), Qty = N(it.Quantity), Unit = Has(it.Unit) ? T(it.Unit).ToUpperInvariant() : "PCS",
                    Price = N(it.UnitPrice), Package = it.PackageNo is { } no ? N(no) : ""
                })]
            }
        };
    }

    /// <summary>Cân trả khách (8.4): cân thực tổng không làm tròn, quy đổi / tính cước làm tròn từng kiện theo hãng.</summary>
    public static (decimal Gross, decimal Volumetric, decimal Chargeable) Weights(IReadOnlyList<OpenApiPackage> packages, string carrier, string hub)
    {
        var rule = ShippingRules.Rule(carrier, hub);
        var gross = packages.Sum(p => (p.Quantity ?? 0) * (p.WeightKg ?? 0));
        var volumetric = packages.Sum(p => ShippingRules.LineVolume(p.Quantity ?? 0,
            ShippingRules.Volume(p.LengthCm ?? 0, p.WidthCm ?? 0, p.HeightCm ?? 0, rule), rule));
        var chargeable = packages.Sum(p => ShippingRules.LineWeight(p.Quantity ?? 0, p.WeightKg ?? 0,
            ShippingRules.Volume(p.LengthCm ?? 0, p.WidthCm ?? 0, p.HeightCm ?? 0, rule), rule));
        return (ShippingRules.Round(gross), ShippingRules.Round(volumetric), ShippingRules.ShipmentWeight(chargeable, rule));
    }

    /// <summary>
    /// Mã nội dung (5.4): trùng reference mà trùng mã này = gửi lại, khác = REFERENCE_CONFLICT. Gồm dịch vụ, loại hàng, nước / mã bưu chính /
    /// tên / địa chỉ 1 người nhận, kiện (SL, cân, kích thước) và tổng giá trị invoice; chữ không phân biệt hoa thường, số theo giá trị.
    /// </summary>
    public static byte[] ContentHash(OpenApiShipmentRequest r)
    {
        var parts = new List<string>
        {
            U(r.Service?.Carrier), U(r.Service?.Hub), U(r.ShipmentType),
            U(r.Receiver?.CountryCode), U(r.Receiver?.PostalCode), U(r.Receiver?.Company), U(r.Receiver?.Address1)
        };
        parts.AddRange((r.Packages ?? []).Select(p => p is null ? "" :
            string.Join(";", N(p.Quantity), N(p.WeightKg), N(p.LengthCm), N(p.WidthCm), N(p.HeightCm))));
        parts.Add(N(InvoiceTotal(r)));
        return SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", parts)));
    }

    public static decimal InvoiceTotal(OpenApiShipmentRequest r) =>
        decimal.Round((r.Invoice?.Items ?? []).Sum(i => (i?.Quantity ?? 0) * (i?.UnitPrice ?? 0)), 2, MidpointRounding.AwayFromZero);

    /// <summary>Vùng sâu vùng xa của chính hãng đã chọn: "Fedex (Tier B)"; không thuộc → null.</summary>
    public static string? RemoteArea(IEnumerable<(string Carrier, string? Tier)> remote, string carrier) =>
        remote.Where(x => string.Equals(x.Carrier, carrier, StringComparison.OrdinalIgnoreCase))
            .Select(x => Has(x.Tier) ? $"{x.Carrier} ({x.Tier})" : x.Carrier).FirstOrDefault();

    /// <summary>Hub AU_AuPost chỉ giao mã trong danh sách (web shared/config/au-post-postcodes.json); thiếu số 0 đầu (800) vẫn khớp 0800.</summary>
    public static bool AuPostServed(string? postal)
    {
        var value = postal?.Trim() ?? "";
        return AuPostCodes.Value.Contains(value.Length is > 0 and < 4 && value.All(char.IsAsciiDigit) ? value.PadLeft(4, '0') : value);
    }

    private static readonly Lazy<HashSet<string>> AuPostCodes = new(() =>
    {
        using var stream = typeof(OpenApiShipmentRules).Assembly.GetManifestResourceStream("VietAnExpress.Shipments.au-post-postcodes.json")
            ?? throw new InvalidOperationException("Thiếu danh sách mã bưu chính AU Post");
        return JsonSerializer.Deserialize<HashSet<string>>(stream)!;
    });

    /// <summary>Đọc lại đơn đã lưu (dữ liệu form) thành các phần body 6.5 — cho GET /shipments.</summary>
    public static (OpenApiShipper Shipper, OpenApiReceiver Receiver, IReadOnlyList<OpenApiPackage> Packages, OpenApiInvoice? Invoice) FromPayload(
        OrderPayload p, string? countryCode)
    {
        var isDoc = string.Equals(p.Shipment.Type, "DOC", StringComparison.OrdinalIgnoreCase);
        var shipper = new OpenApiShipper
        {
            Company = Null(p.Shipper.Company), Contact = Null(p.Shipper.Contact), Phone = Null(p.Shipper.Tel), Email = Null(p.Shipper.Email),
            Address = Null(p.Shipper.Address), TaxId = Null(p.Shipper.TaxId), OriginalShipper = Null(p.Shipper.OriginalShipper)
        };
        var receiver = new OpenApiReceiver
        {
            CountryCode = Null(p.Receiver.CountryCode) ?? countryCode, Company = Null(p.Receiver.Company), Contact = Null(p.Receiver.Contact),
            Phone = Null(p.Receiver.Tel), Email = Null(p.Receiver.Email), TaxId = Null(p.Receiver.TaxId), IossNo = Null(p.Receiver.IossNo),
            EoriNo = Null(p.Receiver.EoriNo), PostalCode = Null(p.Receiver.Postal), City = Null(p.Receiver.City), State = Null(p.Receiver.State),
            Address1 = Null(p.Receiver.Addr1), Address2 = Null(p.Receiver.Addr2), Address3 = Null(p.Receiver.Addr3)
        };
        IReadOnlyList<OpenApiPackage> packages = isDoc || p.Packages.Count == 0
            ? [new OpenApiPackage { Quantity = (int?)D(p.Shipment.Pieces) ?? 1, WeightKg = D(p.Shipment.GrossWeight) }]
            : [.. p.Packages.Select(k => new OpenApiPackage
            {
                Quantity = (int?)D(k.Qty), WeightKg = D(k.Weight), LengthCm = D(k.Length), WidthCm = D(k.Width), HeightCm = D(k.Height),
                PackageType = Null(LegacyOrderFactory.PackTypeCode(k).Replace(' ', '_'))
            })];
        var export = p.Invoice.ExportType.Trim();
        var known = ExportTypes.Contains(export.ToUpperInvariant());
        var invoice = isDoc ? null : new OpenApiInvoice
        {
            Currency = Null(p.Invoice.Currency), ExportType = export.Length == 0 ? null : known ? export.ToUpperInvariant() : "OTHER",
            ExportReason = known ? null : Null(export), ShippingFee = D(p.Invoice.ShippingFee),
            Items = [.. p.Invoice.Items.Select(i => new OpenApiInvoiceItem
            {
                DescriptionEn = Null(i.DescEn), DescriptionVi = Null(i.DescVi), Manufacturer = Null(i.Manufacturer), OriginCountry = Null(i.Origin),
                HsCode = Null(i.Hs), Quantity = D(i.Qty), Unit = Null(i.Unit), UnitPrice = D(i.Price), PackageNo = (int?)D(i.Package)
            })]
        };
        return (shipper, receiver, packages, invoice);
    }

    private static void Required(List<OpenApiFieldError> e, string field) => e.Add(new(field, "REQUIRED", "Bắt buộc"));

    private static void Text(List<OpenApiFieldError> e, string field, string? value, int max, bool required = false)
    {
        if (!Has(value)) { if (required) Required(e, field); return; }
        if (value!.Trim().Length > max) e.Add(new(field, "TOO_LONG", $"Tối đa {max} ký tự"));
        else if (value.Any(char.IsControl)) e.Add(new(field, "INVALID_FORMAT", "Không gửi ký tự điều khiển"));
    }

    /// <summary>Số &gt; 0 (và tối đa <paramref name="decimals"/> chữ số lẻ); true = có giá trị hợp lệ.</summary>
    private static bool Positive(List<OpenApiFieldError> e, string field, decimal? value, bool required = false, int? decimals = null)
    {
        if (value is null) { if (required) Required(e, field); return false; }
        if (value <= 0) { e.Add(new(field, "MUST_BE_POSITIVE", "Phải lớn hơn 0")); return false; }
        if (decimals is { } d && decimal.Round(value.Value, d) != value) { e.Add(new(field, "INVALID_FORMAT", $"Tối đa {d} chữ số lẻ")); return false; }
        return true;
    }

    private static bool Has(string? value) => !string.IsNullOrWhiteSpace(value);
    private static string T(string? value) => value?.Trim() ?? "";
    private static string? Null(string? value) => Has(value) ? value!.Trim() : null;
    private static string U(string? value) => T(value).ToUpperInvariant();
    private static string N(decimal? value) => value is { } v ? (v / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture) : "";
    private static decimal? D(string? value) =>
        decimal.TryParse(value?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null;

    [GeneratedRegex("^[A-Z]{2}$")] private static partial Regex IsoCountry();
    [GeneratedRegex("^IM[0-9]{10}$", RegexOptions.IgnoreCase)] private static partial Regex Ioss();
    [GeneratedRegex("^[A-Za-z]{2}[A-Za-z0-9]{1,15}$")] private static partial Regex Eori();
    [GeneratedRegex("^([0-9]{6}|[0-9]{8}|[0-9]{10})$")] private static partial Regex HsCode();
}
