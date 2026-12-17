using VietAnExpress.Shipments.OpenApi;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class OpenApiShipmentRulesTests
{
    // Ví dụ request ở web/docs/OPEN_API.md 6.5.
    private static OpenApiShipmentRequest Sample(string? email = "john@abctrading.com", decimal weight = 3.2m, string type = "PACK",
        List<OpenApiInvoiceItem>? items = null) => new()
    {
        Reference = "SO-2026-000123",
        Service = new OpenApiServiceRef("DHL", "Singapore"),
        ShipmentType = type,
        Description = "Women's dresses",
        Receiver = new OpenApiReceiver
        {
            CountryCode = "US", Company = "ABC TRADING LLC", Contact = "John Smith", Phone = "+1 415 555 0100", Email = email,
            PostalCode = "94105", City = "San Francisco", State = "CA", Address1 = "100 Market Street", Address2 = "Suite 300"
        },
        Packages = [new OpenApiPackage { Quantity = 2, WeightKg = weight, LengthCm = 40, WidthCm = 30, HeightCm = 20, PackageType = "CARTON" }],
        Invoice = new OpenApiInvoice
        {
            Currency = "USD", ExportType = "SAMPLE", ShippingFee = 0,
            Items = items ??
            [
                new OpenApiInvoiceItem { DescriptionEn = "Women's cotton dress", DescriptionVi = "Váy cotton nữ", HsCode = "620442", Quantity = 10, Unit = "PCS", UnitPrice = 12.5m },
                new OpenApiInvoiceItem { DescriptionEn = "Silk scarf", Quantity = 5, Unit = "PCS", UnitPrice = 8 }
            ]
        }
    };

    [Fact]
    public void Vi_du_tai_lieu_hop_le()
    {
        var (failure, shape) = OpenApiShipmentRules.Check(Sample());
        Assert.Null(failure);
        Assert.False(shape!.IsDoc);
        Assert.Equal(2, shape.Pieces);
        Assert.Empty(shape.Warnings);
    }

    [Fact]
    public void Can_theo_vi_du_tai_lieu_DHL_2_kien_40x30x20_3_2kg()
    {
        var (gross, volumetric, chargeable) = OpenApiShipmentRules.Weights(Sample().Packages!, "DHL", "Singapore");
        Assert.Equal(6.4m, gross);
        Assert.Equal(10m, volumetric);
        Assert.Equal(10m, chargeable);
    }

    [Fact]
    public void Thieu_truong_bao_REQUIRED_theo_duong_dan()
    {
        var r = Sample();
        var bad = new OpenApiShipmentRequest
        {
            Reference = r.Reference, Service = r.Service, ShipmentType = "PACK", Description = r.Description, Packages = r.Packages, Invoice = r.Invoice,
            Receiver = new OpenApiReceiver { CountryCode = "US", Company = "A", Contact = "B", Phone = "1", Address1 = new string('x', 31), Address2 = "y" }
        };
        var (failure, _) = OpenApiShipmentRules.Check(bad);
        Assert.Equal(OpenApiResult.ValidationError, failure!.Result);
        Assert.Contains(failure.Errors!, e => e is { Field: "receiver.city", Code: "REQUIRED" });
        Assert.Contains(failure.Errors!, e => e is { Field: "receiver.state", Code: "REQUIRED" });
        Assert.Contains(failure.Errors!, e => e is { Field: "receiver.address1", Code: "TOO_LONG" });
    }

    [Fact]
    public void Don_gia_0_va_so_luong_le_voi_PCS_bi_tu_choi()
    {
        var (failure, _) = OpenApiShipmentRules.Check(Sample(items: [new OpenApiInvoiceItem { DescriptionEn = "A", Quantity = 1.5m, Unit = "PCS", UnitPrice = 0 }]));
        Assert.Contains(failure!.Errors!, e => e is { Field: "invoice.items[0].unitPrice", Code: "MUST_BE_POSITIVE" });
        Assert.Contains(failure.Errors!, e => e is { Field: "invoice.items[0].quantity", Code: "INVALID_FORMAT" });
    }

    [Fact]
    public void Hang_hoa_khong_invoice_bao_INVOICE_REQUIRED()
    {
        var (failure, _) = OpenApiShipmentRules.Check(Sample(items: []));
        Assert.Equal(OpenApiResult.InvoiceRequired, failure!.Result);
    }

    [Fact]
    public void Chung_tu_nang_hon_2kg_tu_chuyen_PACK_co_canh_bao()
    {
        var (failure, shape) = OpenApiShipmentRules.Check(Sample(type: "DOC", weight: 1.5m));
        Assert.Null(failure);
        Assert.False(shape!.IsDoc);
        Assert.Contains(shape.Warnings, w => w.Code == "CONVERTED_TO_PACK");

        (failure, shape) = OpenApiShipmentRules.Check(Sample(type: "DOC", weight: 0.5m, items: []));
        Assert.Null(failure);
        Assert.True(shape!.IsDoc);
    }

    [Fact]
    public void IOSS_ngoai_EU_khong_duoc_dung()
    {
        var r = Sample();
        var bad = new OpenApiShipmentRequest
        {
            Reference = r.Reference, Service = r.Service, ShipmentType = "PACK", Description = r.Description, Packages = r.Packages, Invoice = r.Invoice,
            Receiver = new OpenApiReceiver
            {
                CountryCode = "US", Company = "A", Contact = "B", Phone = "1", City = "C", State = "CA", Address1 = "a", Address2 = "b", IossNo = "IM1234567890"
            }
        };
        Assert.Contains(OpenApiShipmentRules.Check(bad).Failure!.Errors!, e => e is { Field: "receiver.iossNo", Code: "NOT_ALLOWED" });
    }

    [Fact]
    public void Ma_noi_dung_bo_qua_email_nhung_doi_theo_kien()
    {
        Assert.Equal(OpenApiShipmentRules.ContentHash(Sample()), OpenApiShipmentRules.ContentHash(Sample(email: "other@x.com")));
        Assert.NotEqual(OpenApiShipmentRules.ContentHash(Sample()), OpenApiShipmentRules.ContentHash(Sample(weight: 3.3m)));
        // 3.2 và 3.20 là cùng số
        Assert.Equal(OpenApiShipmentRules.ContentHash(Sample(weight: 3.2m)), OpenApiShipmentRules.ContentHash(Sample(weight: 3.20m)));
    }

    [Fact]
    public void Hub_moi_kien_1_bill_bat_buoc_packageNo_du_moi_kien()
    {
        Assert.Equal(OpenApiResult.PackageNoRequired, OpenApiShipmentRules.PackageNumbers(Sample(), 2)!.Result);
        var ok = Sample(items:
        [
            new OpenApiInvoiceItem { DescriptionEn = "A", Quantity = 1, UnitPrice = 1, PackageNo = 1 },
            new OpenApiInvoiceItem { DescriptionEn = "B", Quantity = 1, UnitPrice = 1, PackageNo = 2 }
        ]);
        Assert.Null(OpenApiShipmentRules.PackageNumbers(ok, 2));
        Assert.Null(OpenApiShipmentRules.PackageNumbers(Sample(), 1));
    }

    [Theory]
    [InlineData("2000", true)]
    [InlineData("800", true)]
    [InlineData("0100", false)]
    public void Ma_buu_chinh_AU_Post(string postal, bool served) => Assert.Equal(served, OpenApiShipmentRules.AuPostServed(postal));

    [Fact]
    public void Du_lieu_form_dung_ten_dich_vu_va_mac_dinh()
    {
        var r = Sample();
        var (_, shape) = OpenApiShipmentRules.Check(r);
        var shipper = new OpenApiShipper { Company = "VA", Contact = "C", Phone = "090", Address = "HCM" };
        var p = OpenApiShipmentRules.ToPayload(r, shape!, "DHL", "Singapore", shipper, "United States");
        Assert.Equal("DHL - Singapore", p.Service.Hub);
        Assert.Equal("SO-2026-000123", p.Service.Reference);
        Assert.Equal("Silk scarf", p.Invoice.Items[1].DescVi); // thiếu tên tiếng Việt → dùng tên tiếng Anh
        Assert.Equal("VN", p.Invoice.Items[1].Origin);
        Assert.Equal("3.2", p.Packages[0].Weight);
        Assert.Equal("6.4", p.Shipment.GrossWeight);
    }
}
