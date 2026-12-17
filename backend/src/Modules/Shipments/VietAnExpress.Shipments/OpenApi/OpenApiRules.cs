using System.Globalization;
using VietAnExpress.SharedKernel.Application;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Hàm thuần dùng chung của Open API — có test.</summary>
internal static class OpenApiRules
{
    /// <summary>Hub chỉ giao mã bưu chính trong danh sách phục vụ (CLAUDE.md: AU_AuPost, 19/11/2026).</summary>
    public static bool PostalCodeRequired(string? carrier, string? hub) =>
        string.Equals(carrier?.Trim(), "Chuyên tuyến", StringComparison.OrdinalIgnoreCase)
        && string.Equals(hub?.Trim(), "AU_AuPost", StringComparison.OrdinalIgnoreCase);

    /// <summary>Giờ trả khách: ISO 8601 giờ Việt Nam kèm múi giờ ("2026-12-17T14:05:00+07:00").</summary>
    public static string Iso(DateTimeOffset utc) =>
        VietnamTime.ToVietnam(utc).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
}
