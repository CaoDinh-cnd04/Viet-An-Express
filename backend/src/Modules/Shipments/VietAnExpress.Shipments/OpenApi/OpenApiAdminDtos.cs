using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Cấu hình Open API của 1 khách (trang nhân viên Việt An) — không bao giờ trả secret.</summary>
internal sealed record OpenApiClientDto(
    int Id, long CustomerId, string Account, bool Active, bool IssueBill, int RatePerMinute,
    string AgreementNo, DateOnly AgreementDate, IReadOnlyList<OpenApiCredentialDto> Credentials, IReadOnlyList<OpenApiIpDto> Ips,
    bool PortalLogin, bool PortalMustChange);

internal sealed record OpenApiCredentialDto(int Id, bool IsTest, string Account, string Last4, bool Active,
    DateTime CreatedAt, DateTime? RevokedAt, DateTime? LastUsedAt);

internal sealed record OpenApiIpDto(string Cidr, string? Note);

/// <summary>Mật khẩu tạm đăng nhập trang dev — chỉ trả 1 lần, khách phải đổi ở lần đăng nhập đầu.</summary>
internal sealed record OpenApiPortalPasswordDto(string Account, string Password, string LoginUrl);

/// <summary>Khóa vừa cấp — secret chỉ trả đúng 1 lần.</summary>
internal sealed record IssuedOpenApiKeyDto(string Account, string Secret, string Last4, bool IsTest);

internal sealed record SaveOpenApiClientRequest(bool Active, bool IssueBill, string? AgreementNo, DateOnly? AgreementDate);
internal sealed record IssueOpenApiKeyRequest(bool IsTest);

internal static class OpenApiErrors
{
    public static readonly Error StaffOnly = Error.Forbidden("STAFF_ONLY", "Chỉ nhân viên Việt An");
    public static readonly Error NotConfigured = Error.BusinessRule("OPEN_API_NOT_CONFIGURED", "Máy chủ chưa cấu hình OpenApi:SecretKey");
    public static readonly Error CustomerNotFound = Error.NotFound("CUSTOMER_NOT_FOUND", "Không tìm thấy khách");
    public static readonly Error NotEnabled = Error.NotFound("OPEN_API_NOT_ENABLED", "Khách chưa được bật Open API");
    public static readonly Error CredentialNotFound = Error.NotFound("CREDENTIAL_NOT_FOUND", "Không tìm thấy khóa");
    public static readonly Error AgreementRequired = Error.Validation("AGREEMENT_REQUIRED", "Nhập số và ngày thỏa thuận Open API đã ký");
}

internal static class OpenApiAdminMapping
{
    public static OpenApiClientDto ToDto(ApiClient c) => new(
        c.Id, c.CustomerId, c.Account, c.Status == ApiClient.Active, c.IssueBill, c.RatePerMinute, c.AgreementNo, c.AgreementDate,
        [.. c.Credentials.OrderByDescending(k => k.Id).Select(k => new OpenApiCredentialDto(
            k.Id, k.IsTest, c.Account + (k.IsTest ? OpenApiAuthRules.TestSuffix : ""), k.SecretLast4, k.Status == ApiCredential.Active,
            k.CreatedAt, k.RevokedAt, k.LastUsedAt))],
        [.. c.Ips.OrderBy(i => i.Cidr).Select(i => new OpenApiIpDto(i.Cidr, i.Note))],
        c.PortalPasswordHash is not null, c.PortalMustChange);
}
