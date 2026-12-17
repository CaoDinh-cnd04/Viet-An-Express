using System.ComponentModel.DataAnnotations;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Cấu hình tra Solid Logistics (Úc, section "Solid", 08/12/2026): API tracking Solid cấp miễn phí, không cần key —
/// GET api/get-tracking-events/con/{ConnectAWB}. Tắt bằng Solid:Enabled = false.
/// </summary>
internal sealed class SolidOptions
{
    public const string Section = "Solid";

    public bool Enabled { get; set; } = true;

    [Required, Url]
    public string BaseUrl { get; set; } = "https://trackingcenter.solidlogistics.com.au";

    /// <summary>Orders.SupplierID của đại lý Solid (dbo.Suppliers "SOLID" = 133), cách nhau "," / ";".</summary>
    public string SupplierIds { get; set; } = "133";

    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Giữ kết quả mỗi mã (kể cả "Solid không có mã") trong bao lâu trước khi hỏi lại.</summary>
    [Range(1, 1440)]
    public int CacheMinutes { get; set; } = 30;
}
