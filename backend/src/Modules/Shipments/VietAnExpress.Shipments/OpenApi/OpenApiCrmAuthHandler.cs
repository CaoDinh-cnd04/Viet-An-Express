using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.Shipments.Contracts;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// CRM (vietan_crm) gọi máy-máy các API nhân viên quản lý Open API: header X-VA-Service-Key = OpenApi:CrmServiceKey,
/// X-VA-Staff-Id = USERS.ID nhân viên đang thao tác bên CRM (CRM đã đăng nhập + kiểm quyền) — ghi CreatedBy / RevokedBy.
/// Khóa trống = tắt. Chỉ cấp quyền vietan.open-api, không làm thay khách.
/// </summary>
internal sealed class OpenApiCrmAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IOptionsMonitor<OpenApiOptions> config)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "OpenApiCrm";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var given = Request.Headers["X-VA-Service-Key"].ToString();
        if (given.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
        if (!KeyMatches(config.CurrentValue.CrmServiceKey, given)) return Task.FromResult(AuthenticateResult.Fail("Sai khóa dịch vụ"));
        if (!int.TryParse(Request.Headers["X-VA-Staff-Id"].ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var staffId) || staffId <= 0)
            return Task.FromResult(AuthenticateResult.Fail("Thiếu X-VA-Staff-Id"));

        var id = staffId.ToString(CultureInfo.InvariantCulture);
        var identity = new ClaimsIdentity(
            [new(VaClaimTypes.Subject, "crm:" + id), new(VaClaimTypes.Name, "crm:" + id), new(VaClaimTypes.VietAnUserId, id),
             new(VaClaimTypes.Permission, ShipmentsPermissions.OpenApi)],
            SchemeName, VaClaimTypes.Name, VaClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    /// <summary>So khóa thời gian cố định (băm trước để không lộ độ dài). Khóa cấu hình ngắn hơn 32 ký tự coi như tắt.</summary>
    internal static bool KeyMatches(string? configured, string given) =>
        configured is { Length: >= 32 } && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(configured)), SHA256.HashData(Encoding.UTF8.GetBytes(given)));
}
