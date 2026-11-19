namespace VietAnExpress.Shipments.Geo;

/// <summary>Thành phố / tỉnh (tên tiếng Anh) của 1 mã bưu chính theo nguồn thứ hai; <see cref="PostalCode"/> = mã nguồn đó trả (để chắc đúng mã).</summary>
internal sealed record PostalCity(string? City, string? State, string? StateCode, string? PostalCode = null);

/// <summary>Available = false khi nguồn lỗi / chưa cấu hình (không cache); City null = nguồn trả lời nhưng không có mã này.</summary>
internal sealed record PostalCityResult(bool Available, PostalCity? City)
{
    public static readonly PostalCityResult Unavailable = new(false, null);
}

/// <summary>
/// Nguồn thứ hai cho tên thành phố theo mã bưu chính (hiện là Geoapify) — chỉ THÊM 1 dòng vào gợi ý mã bưu chính ở các nước GeoNames hay trả
/// phường / quận / tên phố (<see cref="PostalExtraRules.Countries"/>); dòng GeoNames giữ nguyên.
/// </summary>
internal interface IPostalCityProvider
{
    Task<PostalCityResult> CityAsync(string countryCode, string postalCode, CancellationToken cancellationToken);
}
