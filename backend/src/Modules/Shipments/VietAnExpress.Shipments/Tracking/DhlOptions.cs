using System.ComponentModel.DataAnnotations;

namespace VietAnExpress.Shipments.Tracking;

/// <summary>
/// Cấu hình tra hành trình DHL trực tiếp (section "Dhl", 18/11/2026) — DHL Shipment Tracking - Unified API (developer.dhl.com).
/// Tác vụ tracking của hệ thống cũ chỉ cập nhật dbo.Order_Tracking vài chục bill / ngày (đo 18/11/2026: 248 bill DHL có mã chưa tra lần nào,
/// 52 bill hành trình cũ hơn 1 ngày) → portal tự hỏi DHL khi có người mở xem bill DHL chưa giao mà hành trình còn trống / đã cũ.
/// Key chỉ để ở User Secrets khi dev / biến môi trường Dhl__ApiKeys (web.config) khi chạy thật. Trống = tắt.
/// </summary>
internal sealed class DhlOptions
{
    public const string Section = "Dhl";

    [Required, Url]
    public string BaseUrl { get; set; } = "https://api-eu.dhl.com";

    /// <summary>1 hoặc nhiều key, cách nhau dấu ";" — dùng lần lượt, key bị DHL báo hết lượt (HTTP 429) thì chuyển key sau.</summary>
    public string ApiKeys { get; set; } = "";

    /// <summary>Hành trình ở Order_Tracking cũ hơn chừng này (giờ) mới hỏi DHL; chưa tra lần nào thì luôn hỏi.</summary>
    [Range(0, 168)]
    public int StaleHours { get; set; } = 2;

    /// <summary>Tối đa số lần gọi DHL mỗi ngày (giờ Việt Nam, tính chung mọi key) — giữ lượt cho tác vụ cũ nếu dùng chung key. Hết thì chỉ dùng Order_Tracking.</summary>
    [Range(0, 100000)]
    public int DailyLimit { get; set; } = 200;

    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Giữ kết quả mỗi mã (kể cả "DHL không có mã") trong bao lâu trước khi hỏi lại.</summary>
    [Range(1, 1440)]
    public int CacheMinutes { get; set; } = 30;
}
