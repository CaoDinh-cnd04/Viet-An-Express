using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>In &amp; cấp bill từ trang Đơn nháp kiểm tra đủ ô bắt buộc như form tạo đơn.</summary>
public class PrintReadinessTests
{
    private static readonly LegacyCustomerRef Customer = new(201008, "SGB EXPRESS HN", "Đức Anh", "0977714964", null);

    private static OrderPayload Full(string hub = "Fedex - Priority", string country = "Singapore", string countryCode = "", string state = "") => new()
    {
        Shipper = new() { Company = "SGB EXPRESS HN", Contact = "Đức Anh", Tel = "0977714964", Address = "241 Tân Xuân, HN", Branch = "TP.HCM" },
        Service = new() { Carrier = "Fedex", Hub = hub },
        Shipment = new() { Type = "PACK", Pieces = "1", GrossWeight = "2" },
        Receiver = new()
        {
            Company = "Jason Teo", Contact = "Jason", Tel = "6591234567", Country = country, CountryCode = countryCode, State = state, City = "SINGAPORE",
            Addr1 = "8 Bhamo Road", Addr2 = "Unit 01"
        },
        Goods = new() { Description = "Watch strap" },
        Packages = [new() { Qty = "1", Weight = "2", Packaging = "Thùng carton", Category = LegacyOrderFactory.MultiCategory }],
        Invoice = new()
        {
            ExportType = "Sample", Items = [new() { DescEn = "Watch strap", DescVi = "Dây đồng hồ", Qty = "1", Unit = "PCS", Price = "5" }]
        }
    };

    [Fact]
    public void Don_du_thong_tin_thi_in_duoc() => Assert.Empty(PrintReadiness.Missing(Full()));

    [Fact]
    public void Don_gia_invoice_bang_0_khong_in_duoc()
    {
        var p = Full();
        p.Invoice.Items[0] = new() { DescEn = "Watch strap", DescVi = "Dây đồng hồ", Qty = "1", Unit = "PCS", Price = "0" };
        Assert.NotEmpty(PrintReadiness.Missing(p));
    }

    [Theory]
    [InlineData("United States", "")]
    [InlineData("Australia", "")]
    [InlineData("Canada", "CA")]
    public void My_Canada_Uc_bat_buoc_tinh_bang(string country, string code)
    {
        Assert.Equal(["Tỉnh / bang (bắt buộc với Mỹ, Canada, Úc)"], PrintReadiness.Missing(Full(country: country, countryCode: code)));
        Assert.Empty(PrintReadiness.Missing(Full(country: country, countryCode: code, state: "NSW")));
        Assert.False(ReceiverStateRule.Required("SG", "Singapore"));
    }

    [Fact]
    public void Chua_chon_hub_thi_khong_in_duoc()
    {
        Assert.Equal(["Hub"], PrintReadiness.Missing(Full(hub: "")));

        // Nháp lưu khi chưa chọn hub: cột Dich_Vu chỉ có tên hãng → không phải "Chờ in".
        var draft = DraftOrders.Build(Full(hub: ""), Customer, new DateTime(2026, 11, 2), null);
        Assert.Equal("Fedex", draft.ServiceName);
        Assert.False(DraftOrders.IsReady(draft));
        Assert.True(DraftOrders.IsReady(DraftOrders.Build(Full(), Customer, new DateTime(2026, 11, 2), null)));
    }

    [Fact]
    public void Bao_ten_cac_o_con_thieu()
    {
        var p = Full();
        var missing = PrintReadiness.Missing(new OrderPayload
        {
            Shipper = p.Shipper, Service = p.Service, Shipment = new() { Type = "PACK" }, Goods = new(), Packages = [],
            Receiver = new() { Company = "Jason Teo", Country = "Singapore", Addr1 = "8 Bhamo Road" },
            Invoice = new() { Items = [new() { DescEn = "Strap", Qty = "1", Unit = "PCS", Price = "" }] }
        });

        Assert.Equal(
            ["Người liên hệ (người nhận)", "Điện thoại người nhận", "Thành phố", "Địa chỉ 2", "Mô tả hàng hóa", "Chi tiết kiện hàng",
             "Hình thức xuất khẩu", "Dòng hàng invoice (tên EN / VN, số lượng, đơn vị, đơn giá > 0)"],
            missing);
    }

    [Fact]
    public void Chua_khai_invoice_van_cap_bill_duoc()
    {
        // Như phần mềm cũ: sale lưu (Update) khi chưa khai invoice vẫn in & cấp bill được (11/11/2026).
        var p = Full();
        var noInvoice = new OrderPayload
        {
            Shipper = p.Shipper, Service = p.Service, Shipment = p.Shipment, Receiver = p.Receiver, Goods = p.Goods, Packages = p.Packages,
            Invoice = new() { ExportType = "", Items = [new() { Unit = "PCS", Origin = "VN" }] } // dòng trống của form
        };
        Assert.Empty(PrintReadiness.Missing(noInvoice));
    }

    [Fact]
    public void Can_kien_khong_bat_buoc_chi_can_so_luong()
    {
        // 12/11/2026: cân/kiện bỏ trống vẫn in & cấp bill được; số lượng kiện vẫn bắt buộc.
        var p = Full();
        OrderPayload With(string qty, string weight) => new()
        {
            Shipper = p.Shipper, Service = p.Service, Shipment = p.Shipment, Receiver = p.Receiver, Goods = p.Goods, Invoice = p.Invoice,
            Packages = [new() { Qty = qty, Weight = weight, Packaging = "Thùng carton", Category = LegacyOrderFactory.MultiCategory }]
        };
        Assert.Empty(PrintReadiness.Missing(With("1", "")));
        Assert.Empty(PrintReadiness.Missing(With("1", "0")));
        Assert.Equal(["Số lượng kiện"], PrintReadiness.Missing(With("0", "2")));
    }

    [Fact]
    public void Chung_tu_chi_can_so_kien_va_can()
    {
        var p = Full();
        var doc = new OrderPayload
        {
            Shipper = p.Shipper, Service = p.Service, Receiver = p.Receiver,
            Shipment = new() { Type = "DOC", Pieces = "1", GrossWeight = "0.5" }
        };
        Assert.Empty(PrintReadiness.Missing(doc));
        Assert.Equal(["Cân nặng"], PrintReadiness.Missing(new OrderPayload
        {
            Shipper = p.Shipper, Service = p.Service, Receiver = p.Receiver, Shipment = new() { Type = "DOC", Pieces = "1" }
        }));
    }

    [Fact]
    public void Hang_hoa_khong_can_van_cho_in_chung_tu_khong_can_thi_khong()
    {
        // 13/11/2026: nháp hàng hóa 0 kg bị chặn bằng câu chung "chưa khai đủ thông tin" dù cân không bắt buộc từ 12/11.
        var pack = DraftOrders.Build(Full(), Customer, new DateTime(2026, 11, 13), null);
        pack.WeightKg = 0;
        Assert.True(DraftOrders.IsReady(pack));

        var doc = DraftOrders.Build(Full(), Customer, new DateTime(2026, 11, 13), null);
        doc.GoodsName = "Document";
        doc.WeightKg = 0;
        Assert.False(DraftOrders.IsReady(doc));
    }

    /// <summary>Bản sao <see cref="Full"/> thay kiện / số kiện (các phần của payload chỉ gán được lúc khởi tạo).</summary>
    private static OrderPayload WithPackages(List<OrderPayload.PackagePart> packages, string pieces = "1")
    {
        var p = Full();
        return new OrderPayload
        {
            Shipper = p.Shipper, Service = p.Service, Receiver = p.Receiver, Goods = p.Goods, Invoice = p.Invoice,
            Shipment = new() { Type = "PACK", Pieces = pieces, GrossWeight = "" }, Packages = packages
        };
    }

    [Fact]
    public void Kien_chi_co_so_luong_van_ghi_dong_va_in_duoc()
    {
        // 13/11/2026: kiện không cân / kích thước trước bị bỏ khi lưu → In báo thiếu "Chi tiết kiện hàng".
        var p = WithPackages([new() { Qty = "2", Packaging = "Thùng carton", Category = LegacyOrderFactory.MultiCategory }], "2");
        var line = Assert.Single(LegacyOrderFactory.PackageLines(p, 1));
        Assert.Equal(2, line.Quantity);
        Assert.Equal(0, line.LengthCm);
        Assert.Empty(PrintReadiness.Missing(p));
    }

    [Fact]
    public void Nhap_cu_khong_co_dong_kien_nhung_du_so_kien_van_in_duoc()
    {
        Assert.Empty(PrintReadiness.Missing(WithPackages([])));
        Assert.Equal(["Chi tiết kiện hàng"], PrintReadiness.Missing(WithPackages([], "0")));
    }
}
