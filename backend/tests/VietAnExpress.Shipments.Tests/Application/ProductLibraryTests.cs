using VietAnExpress.Shipments.Catalog;
using VietAnExpress.Shipments.OrderData;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class ProductLibraryTests
{
    private static LegacyInvoiceLine Line(long id, int orderId, string en, decimal price, string? vi = "Đầm", string? hs = "62044220", string? unit = "PCS") => new()
    {
        Id = id, OrderId = orderId, DescriptionEn = en, DescriptionVi = vi, HsCode = hs, Unit = unit, Origin = "VN",
        Manufacturer = "LE GA CO., LTD", Quantity = 2, UnitPrice = price, Currency = "USD"
    };

    [Fact]
    public void Moi_mat_hang_1_dong_gia_lan_khai_gan_nhat_moi_dung_truoc()
    {
        // mới nhất trước (Id giảm dần)
        var lines = new[]
        {
            Line(9, 3, "Dress", 12.5m),
            Line(8, 3, "Scarf", 5m, vi: null, hs: null, unit: null),
            Line(5, 2, "DRESS ", 10m),        // cùng mặt hàng (khác hoa thường, khoảng trắng) → bỏ
            Line(4, 2, "Dress", 10m, hs: "62044290"), // khác HS → mặt hàng khác
            new() { Id = 1, OrderId = 1 }     // dòng không tên → bỏ
        };

        var library = ProductLibrary.Build(lines, max: 10);

        Assert.Equal(["Dress", "Scarf", "Dress"], library.Select(p => p.DescEn));
        Assert.Equal("12.5", library[0].Price);
        Assert.Equal(("PCS", "", ""), (library[1].Unit, library[1].Hs, library[1].DescVi));
        Assert.Equal("62044290", library[2].Hs);
        Assert.Single(ProductLibrary.Build(lines, max: 1));
    }

    [Fact]
    public void Khoa_mat_hang_on_dinh_khong_phan_biet_hoa_thuong()
    {
        var a = ProductLibrary.ToDto(Line(9, 3, "Dress", 12.5m));
        var b = ProductLibrary.ToDto(Line(5, 2, " DRESS", 10m));

        Assert.Equal(a.Id, b.Id);
        Assert.True(ProductLibrary.IsValidKey(a.Id));
        Assert.NotEqual(a.Id, ProductLibrary.ToDto(Line(4, 2, "Dress", 10m, hs: "62044290")).Id);
        Assert.False(ProductLibrary.IsValidKey("9"));
        Assert.False(ProductLibrary.IsValidKey(a.Id.ToUpperInvariant()));
    }

    [Fact]
    public void Mat_hang_yeu_thich_len_dau_mat_hang_da_xoa_bi_an()
    {
        var lines = new[] { Line(9, 3, "Dress", 12.5m), Line(8, 3, "Scarf", 5m), Line(7, 3, "Shirt", 8m) };
        var key = (string en) => ProductLibrary.ToDto(lines.First(l => l.DescriptionEn == en)).Id;
        var marks = new Dictionary<string, ProductMark>
        {
            [key("Shirt")] = new(IsFavorite: true, IsDeleted: false),
            [key("Scarf")] = new(IsFavorite: false, IsDeleted: true)
        };

        var library = ProductLibrary.Build(lines, max: 10, marks);

        Assert.Equal(["Shirt", "Dress"], library.Select(p => p.DescEn));
        Assert.Equal([true, false], library.Select(p => p.IsFavorite));
    }

    [Fact]
    public void Thu_vien_30_dong_van_giu_mat_hang_yeu_thich_cu()
    {
        var lines = new[] { Line(9, 3, "Dress", 12.5m), Line(8, 3, "Scarf", 5m), Line(7, 3, "Shirt", 8m) };
        var shirt = ProductLibrary.ToDto(lines[2]).Id;
        var library = ProductLibrary.Build(lines, max: 1, new Dictionary<string, ProductMark> { [shirt] = new(true, false) });
        Assert.Equal(["Shirt"], library.Select(p => p.DescEn));
    }

    [Fact]
    public void Nhan_vien_Viet_An_yeu_thich_theo_nhan_vien_da_xoa_theo_khach()
    {
        var customer = new Dictionary<string, ProductMark> { ["a"] = new(true, false), ["b"] = new(false, true) };
        var marks = ProductLibrary.StaffMarks(customer, ["c", "b"]);
        Assert.False(marks.ContainsKey("a")); // yêu thích của khách không áp cho nhân viên
        Assert.Equal(new ProductMark(false, true), marks["b"]); // khách đã xóa → vẫn ẩn
        Assert.Equal(new ProductMark(true, false), marks["c"]);
    }

    [Fact]
    public void Invoice_cu_gom_theo_don_moi_nhat_truoc()
    {
        var newer = new LegacyOrder { Id = 3, OrderNumber = 90000003, ConsigneeName = "LINEX", CreateDate = new DateTime(2026, 9, 29), Currency = "SGD" };
        var older = new LegacyOrder { Id = 2, OrderNumber = 90000002, ConsigneeName = "ACME", CreateDate = new DateTime(2026, 9, 1) };
        var lines = new[]
        {
            new CustomerInvoiceLine(Line(9, 3, "Scarf", 5m), newer),
            new CustomerInvoiceLine(Line(7, 3, "Dress", 12.5m), newer),
            new CustomerInvoiceLine(Line(5, 2, "Shirt", 8m), older)
        };

        var recent = ProductLibrary.Recent(lines, max: 10);

        Assert.Equal(["90000003", "90000002"], recent.Select(r => r.Bill));
        Assert.Equal(("LINEX", "29/09/2026", "USD"), (recent[0].Cnee, recent[0].Date, recent[0].Currency));
        Assert.Equal(["Dress", "Scarf"], recent[0].Items.Select(i => i.DescEn)); // giữ thứ tự khai trong đơn
        Assert.Single(ProductLibrary.Recent(lines, max: 1));
    }

    [Fact]
    public void Tim_invoice_gop_bill_portal_va_phan_mem_cu_trung_so_lay_ban_portal()
    {
        DatedInvoice Inv(string bill, int day, string en, long customer = 1) => new(customer, new DateTime(2026, 11, day),
            InvoiceSearch.ToInvoice(bill, " ACME ", new DateTime(2026, 11, day), null, en.Length == 0 ? [] : [Line(1, 1, en, 3m)]));

        var merged = InvoiceSearch.Merge(
            [Inv("6194898", 10, "Dress")],
            [Inv("6194898", 9, "Old"), Inv("5000001", 12, "Scarf"), Inv("5000002", 15, "")],
            max: 10);

        Assert.Equal(["5000001", "6194898"], merged.Select(x => x.Invoice.Bill)); // mới nhất trước, bỏ bill không có mặt hàng
        Assert.Equal("Dress", merged[1].Invoice.Items[0].DescEn);                // trùng số bill → bản portal
        Assert.Equal(("ACME", "12/11/2026", "USD"), (merged[0].Invoice.Cnee, merged[0].Invoice.Date, merged[0].Invoice.Currency));
        Assert.Single(InvoiceSearch.Merge([Inv("1", 1, "A")], [Inv("2", 2, "B")], max: 1));
    }
}
