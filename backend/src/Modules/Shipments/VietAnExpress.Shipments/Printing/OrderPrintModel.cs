using System.Net;
using System.Text;
using VietAnExpress.Shipments.Catalog;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Printing;

/// <summary>1 dòng hàng trên invoice / CVCK. <paramref name="Description"/> là tên tiếng Anh.</summary>
/// <paramref name="Package"/>: kiện số mấy khi đơn khai invoice riêng từng kiện; null = invoice chung.
internal sealed record PrintItem(string Description, decimal Quantity, string Unit, decimal UnitPrice, string? HsCode, string? Origin,
    string? DescriptionVi = null, string? Manufacturer = null, int? Package = null)
{
    public decimal Amount => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);

    /// <summary>"Tên tiếng Anh / Tên tiếng Việt" như mẫu hệ thống cũ; thiếu tên Việt thì chỉ tên Anh.</summary>
    public string Name(string separator = " / ") =>
        string.IsNullOrWhiteSpace(DescriptionVi) ? Description.Trim() : $"{Description.Trim()}{separator}{DescriptionVi.Trim()}";
}

/// <summary>
/// Dữ liệu 1 đơn để in: dòng dbo.MaVanDon + dòng hàng và dòng kiện (nếu đơn tạo trên portal còn giữ form).
/// </summary>
internal sealed record OrderPrintModel(LegacyOrder Order, IReadOnlyList<PrintItem> Items, IReadOnlyList<PrintPackage>? PackageLines = null)
{
    /// <summary>DDU / DDP khi lệnh in lúc tạo đơn gửi kèm (không lưu database) — in lên invoice; null = không in dòng này.</summary>
    public string? DutyTerms { get; init; }

    /// <summary>NV kinh doanh in trên bill / vận đơn nhãn: họ + tên của TCustomer.Staff_ID (USERS), lấy lúc in như hệ thống cũ.</summary>
    public string? SalesName { get; init; }

    /// <summary>Tên ngắn trên shipping mark: USERS.LAST_NAME, in dạng [Thúy Kiều (Sale)] như hệ thống cũ; LAST_NAME trống thì FIRST_NAME, chỉ là phần trong ngoặc thì FIRST_NAME + LAST_NAME (19/11/2026).</summary>
    public string? SalesShortName { get; init; }

    /// <summary>Khách mới còn thiếu hồ sơ theo nhãn của CMS lúc in — liên 2 bill A4 in ô "Khách mới" (04/12/2026).</summary>
    public bool NewCustomer { get; init; }

    /// <summary>Logo riêng của khách (data URL) thay logo Việt An trên shipping mark; null = dùng logo Việt An.</summary>
    public string? ShippingMarkLogo { get; init; }

    /// <summary>
    /// Mã dịch vụ in dưới số bill (TBaseCode.Option2 như bill cũ, vd "CT-Au_Toll (Tp/Mp)") — điền ở PrintOrdersHandler bằng đúng câu SQL
    /// của proc in bill cũ (<see cref="LegacyServiceCodeReader"/>); null (không khớp danh mục) → "Hãng - Hub".
    /// </summary>
    public string? ServiceCode { get; init; }

    public string ServiceText => ServiceCode ?? (Order.ServiceName ?? "").Trim().Replace("|", " - ");

    /// <summary>
    /// Mã nước đến (2 ký tự) tra từ dbo.Countries theo ConsigneeCountryID / tên nước — tên trong bảng cũ kiểu "Korea, South"
    /// không khớp tên chuẩn nên phải tra bảng; null = đoán theo tên (<see cref="BillA4.CountryCode"/>).
    /// </summary>
    public string? DestinationCode { get; init; }

    public string Destination => string.IsNullOrWhiteSpace(DestinationCode)
        ? BillA4.CountryCode(Order.ConsigneeCountry)
        : DestinationCode.Trim().ToUpperInvariant();

    public IReadOnlyList<PrintPackage> Packages => PackageLines ?? [];

    public string Bill => BillOverride ?? LegacyOrderView.BillOf(Order);

    /// <summary>Số bill in thay số của MaVanDon — đơn khóa thử Open API ("T0000012") không có dòng MaVanDon.</summary>
    public string? BillOverride { get; init; }

    /// <summary>Tổng số kiện / cân thực: theo dòng kiện nếu có, không thì theo dbo.MaVanDon.</summary>
    public int TotalPieces => Packages.Count > 0 ? Packages.Sum(p => p.Qty) : Order.Pieces ?? 1;
    public decimal TotalGrossKg => Packages.Count > 0 ? Packages.Sum(p => p.GrossKg) : Order.WeightKg ?? 0;

    /// <summary>Nước người gửi in trên chứng từ — đơn nội địa (chưa khai hoặc mã nước 231) là "Viet Nam".</summary>
    public string SenderCountryText => Order.SenderCountryId is null or 231 ? "Viet Nam" : "";

    /// <summary>Đơn khai invoice riêng từng kiện (có dòng hàng mang số kiện) → in mỗi kiện 1 invoice.</summary>
    public bool InvoicePerPackage => Items.Any(i => i.Package is not null);

    /// <summary>Dòng kiện tách thành từng kiện (SL 3 → 3 kiện SL 1), theo thứ tự: kiện số n là phần tử thứ n - 1.</summary>
    public IReadOnlyList<PrintPackage> SinglePackages =>
        [.. Packages.SelectMany(p => Enumerable.Repeat(p with { Qty = 1, StoredVolumeKg = p.Qty > 0 && p.StoredVolumeKg is { } v ? v / p.Qty : null,
            StoredChargeableKg = p.Qty > 0 && p.StoredChargeableKg is { } cw ? cw / p.Qty : null },
            Math.Max(0, p.Qty)))];

    /// <summary>
    /// Dòng hàng in trên invoice / CVCK = đúng dòng đã khai. Chưa khai thì không tự điền dòng nào — bảng in trống để ghi tay
    /// (11/11/2026; trước tự tạo 1 dòng từ tên hàng + giá trị đơn, người dùng: "không nhập gì mà vẫn hiển thị invoice").
    /// </summary>
    public IReadOnlyList<PrintItem> InvoiceLines => Items;
}

/// <summary>1 dòng kiện (từ form đơn portal): số kiện cùng kích thước, D×R×C (cm), cân 1 kiện (kg).</summary>
/// <param name="StoredChargeableKg">Cân tính cước cả dòng đã lưu (MaVanDon_PCS_DIM.ChargeWeight × SL) — in ô "TL tính cước" của bill A4.</param>
internal sealed record PrintPackage(int Qty, decimal Length, decimal Width, decimal Height, decimal WeightKg, decimal? StoredVolumeKg = null,
    decimal? StoredChargeableKg = null)
{
    public decimal GrossKg => Qty * WeightKg;
    /// <summary>Cân quy đổi = D×R×C / 5000 cho mỗi kiện.</summary>
    public decimal VolumeKg => StoredVolumeKg ?? Qty * Length * Width * Height / BillA4.VolumeDivisor;
}
