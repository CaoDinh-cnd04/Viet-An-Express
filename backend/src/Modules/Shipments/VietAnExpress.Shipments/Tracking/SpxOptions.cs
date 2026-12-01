using System.ComponentModel.DataAnnotations;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Cấu hình tra SPX Express Singapore (section "Spx", 25/11/2026 — tạm nối): gọi API công khai của trang tra cứu spx.sg, không cần key.
/// Tắt bằng Spx:Enabled = false.
/// </summary>
internal sealed class SpxOptions
{
    public const string Section = "Spx";

    public bool Enabled { get; set; } = true;

    [Required, Url]
    public string BaseUrl { get; set; } = "https://spx.sg";

    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>Giữ kết quả mỗi mã (kể cả "SPX không có mã") trong bao lâu trước khi hỏi lại.</summary>
    [Range(1, 1440)]
    public int CacheMinutes { get; set; } = 30;
}
