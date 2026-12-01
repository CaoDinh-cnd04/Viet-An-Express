namespace VietAnExpress.Shipments.Geo;

/// <summary>Thành phố / tỉnh (tên tiếng Anh) của 1 mã bưu chính theo nguồn thứ hai; <see cref="PostalCode"/> = mã nguồn đó trả.</summary>
internal sealed record PostalCity(string? City, string? State, string? StateCode, string? PostalCode = null);

/// <summary>Available = false khi nguồn lỗi / chưa cấu hình (không cache lâu); Items rỗng = nguồn trả lời nhưng không có mã nào.</summary>
internal sealed record PostalCitiesResult(bool Available, IReadOnlyList<PostalCity> Items)
{
    public static readonly PostalCitiesResult Unavailable = new(false, []);
}

/// <summary>
/// Nguồn thứ hai cho gợi ý mã bưu chính (hiện là Geoapify): tìm các mã bắt đầu bằng chữ đang gõ, gọi cùng lúc với GeoNames (25/11/2026);
/// <see cref="PostalExtraRules.Combine"/> gộp vào danh sách GeoNames.
/// </summary>
internal interface IPostalCityProvider
{
    Task<PostalCitiesResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken);
}
