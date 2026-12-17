using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.DeveloperPortal;

internal sealed record DevLoginRequest(string? Account, string? Password, bool Remember);
internal sealed record DevSessionDto(string Token, DateTimeOffset ExpiresAt, bool MustChangePassword);
internal sealed record DevChangePasswordRequest(string? Current, string? New);
internal sealed record DevPasswordRequest(string? Password);
internal sealed record DevIpRequest(string? Cidr, string? Note);
internal sealed record DevLiveRequest(string? Note);
internal sealed record DevSecretDto(string Account, string Secret);

internal sealed record DevCredentialDto(int Id, string Last4, bool Active, DateTime CreatedAt, DateTime? RevokedAt, DateTime? LastUsedAt);
internal sealed record DevEnvDto(bool Enabled, string Account, IReadOnlyList<DevCredentialDto> Credentials);
internal sealed record DevIpDto(string Cidr, string? Note, DateTime CreatedAt);

internal sealed record DevAccountDto(
    string Account, string CustomerName, string CustomerCode, bool Active, bool IssueBill, int RatePerMinute,
    string AgreementNo, DateOnly AgreementDate, bool MustChangePassword, DevEnvDto Test, DevEnvDto Live, IReadOnlyList<DevIpDto> Ips);

internal sealed record DevStepsDto(bool KeyIssued, bool CalledApi, bool FirstOrder, bool Simulated, bool LiveEnabled);
internal sealed record DevOverviewDto(int OrdersToday, int Orders30Days, int Requests24h, int Errors24h, DevStepsDto Steps);

/// <summary>Đơn ở danh sách: Id = ApiShipment.Id (thật) / ApiSandboxShipment.Id (thử).</summary>
internal sealed record DevShipmentRow(
    int Id, string Reference, string? BillCode, string? Receiver, string? Country, string? Service, string Status, string? CancelStatus, DateTime CreatedAt);

internal sealed record DevLogRow(DateTime At, string Endpoint, int HttpStatus, string Result, int DurationMs, string? Detail, string RequestId, int? ShipmentId);

internal sealed record DevPage<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

internal static class DevErrors
{
    public static readonly Error LoginFailed = Error.Unauthorized("DEV_LOGIN_FAILED", "Sai tài khoản hoặc mật khẩu");
    public static readonly Error Locked = Error.Unauthorized("DEV_LOGIN_LOCKED", "Sai mật khẩu nhiều lần — thử lại sau 15 phút");
    public static readonly Error Disabled = Error.BusinessRule("OPEN_API_NOT_CONFIGURED", "Open API chưa bật trên máy chủ");
    public static readonly Error WrongPassword = Error.Validation("DEV_WRONG_PASSWORD", "Mật khẩu hiện tại không đúng");
    public static readonly Error WeakPassword = Error.Validation("DEV_WEAK_PASSWORD", $"Mật khẩu mới tối thiểu {DevPasswords.MinLength} ký tự, có chữ và số");
    public static readonly Error EnvClosed = Error.Forbidden("DEV_ENV_CLOSED", "Môi trường này chưa được mở cho tài khoản");
    public static readonly Error IpInvalid = Error.Validation("DEV_IP_INVALID", "IP / dải IP không hợp lệ (vd 203.162.10.25 hoặc 113.161.0.0/24)");
    public static readonly Error IpLimit = Error.Validation("DEV_IP_LIMIT", "Tối đa 20 IP");
    public static readonly Error NotFound = Error.NotFound("DEV_NOT_FOUND", "Không tìm thấy");
}
