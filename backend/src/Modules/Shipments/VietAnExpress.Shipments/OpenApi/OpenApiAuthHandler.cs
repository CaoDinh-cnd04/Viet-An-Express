using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.Shipments.Contracts;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Xác thực Open API bằng chữ ký HMAC (web/docs/OPEN_API.md mục 4). Thành công → người dùng = tài khoản chính của khách
/// (claim customer_id + quyền khách), nên các handler sẵn có (OrderAccess…) chạy đúng phạm vi khách đó.
/// </summary>
internal sealed class OpenApiAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    OpenApiSecrets secrets, OpenApiRequestGuard guard, TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "OpenApi";
    public const string TestClaim = "openapi_test";

    private static readonly string[] Permissions =
        [ShipmentsPermissions.View, ShipmentsPermissions.Create, ShipmentsPermissions.Update, ShipmentsPermissions.IssueBill];

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var ctx = OpenApiRequestContext.Of(Context);
        var header = Request.Headers;
        string account = header["X-VA-Account"].ToString().Trim(), timestamp = header["X-VA-Timestamp"].ToString().Trim(),
            nonce = header["X-VA-Nonce"].ToString().Trim(), signature = header["X-VA-Signature"].ToString().Trim();

        if (!secrets.Enabled) return Fail(ctx, OpenApiResult.ApiDisabled, "Open API chưa được bật trên máy chủ");
        if (account.Length is 0 or > 40) return Fail(ctx, OpenApiResult.AccountInvalid, "Thiếu hoặc sai X-VA-Account");

        var (baseAccount, isTest) = OpenApiAuthRules.SplitAccount(account);
        var store = Context.RequestServices.GetRequiredService<OpenApiClientStore>();
        var key = await store.FindAsync(baseAccount, isTest, Context.RequestAborted);
        if (key is null) return Fail(ctx, OpenApiResult.AccountInvalid, "Tài khoản API không tồn tại hoặc khóa đã bị thu hồi");
        ctx.Key = key;
        if (key.Status != ApiClient.Active) return Fail(ctx, OpenApiResult.ApiDisabled, "Tài khoản API đang tạm khóa — liên hệ CS Việt An");
        if (!OpenApiAuthRules.IpAllowed(key.Ips, Context.Connection.RemoteIpAddress))
            return Fail(ctx, OpenApiResult.IpNotAllowed, $"IP {Context.Connection.RemoteIpAddress} không nằm trong danh sách được phép");
        if (!OpenApiAuthRules.TimestampFresh(timestamp, clock.GetUtcNow()))
            return Fail(ctx, OpenApiResult.TimestampExpired, "X-VA-Timestamp sai hoặc lệch giờ máy chủ quá 5 phút");
        if (!OpenApiAuthRules.NonceValid(nonce)) return Fail(ctx, OpenApiResult.SignatureInvalid, "X-VA-Nonce phải dài 16–64 ký tự");

        var toSign = OpenApiAuthRules.StringToSign(timestamp, nonce, Request.Method, RawTarget(), await ReadBodyAsync());
        if (!OpenApiAuthRules.SignatureMatches(OpenApiAuthRules.Sign(key.Secret, toSign), signature))
            return Fail(ctx, OpenApiResult.SignatureInvalid, "Sai chữ ký X-VA-Signature", key.IsTest ? toSign : null);
        if (!guard.TryUseNonce(account.ToUpperInvariant(), nonce))
            return Fail(ctx, OpenApiResult.NonceReused, "X-VA-Nonce đã dùng — mỗi request một nonce mới");
        if (guard.TryAcquire($"{key.ClientId}:{key.IsTest}", key.RatePerMinute) is { } wait)
            return Fail(ctx, OpenApiResult.RateLimited, $"Vượt {key.RatePerMinute} request / phút — thử lại sau {wait} giây", retryAfter: wait);

        if (guard.ShouldWriteLastUsed(key.CredentialId)) await TouchAsync(key.CredentialId);
        return AuthenticateResult.Success(new AuthenticationTicket(Principal(key), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) => WriteFailureAsync();
    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) => WriteFailureAsync();

    private Task WriteFailureAsync()
    {
        var ctx = OpenApiRequestContext.Of(Context);
        var (result, message, toSign, retryAfter) = ctx.AuthFailure ?? (OpenApiResult.AccountInvalid, "Thiếu thông tin xác thực", null, null);
        if (retryAfter is { } s) Response.Headers.RetryAfter = s.ToString(CultureInfo.InvariantCulture);
        return OpenApiJson.WriteAsync(Context, ctx.Envelope(result, message, stringToSign: toSign), result.Status);
    }

    private static AuthenticateResult Fail(OpenApiRequestContext ctx, OpenApiResult result, string message,
        string? stringToSign = null, int? retryAfter = null)
    {
        ctx.AuthFailure = (result, message, stringToSign, retryAfter);
        return AuthenticateResult.Fail(result.Code);
    }

    private static ClaimsPrincipal Principal(OpenApiKey key) => Principal(key.ClientId, key.CustomerId, key.Account, key.IsTest);

    /// <summary>Danh tính tài khoản chính của khách (dùng chung các use case portal, giới hạn 6 tháng) — cả trang in link nhãn.</summary>
    internal static ClaimsPrincipal Principal(int clientId, int customerId, string account, bool isTest)
    {
        var claims = new List<Claim>
        {
            new(VaClaimTypes.Subject, "api:" + clientId.ToString(CultureInfo.InvariantCulture)),
            new(VaClaimTypes.Name, account),
            new(VaClaimTypes.CustomerId, customerId.ToString(CultureInfo.InvariantCulture)),
            new(TestClaim, isTest ? "1" : "0")
        };
        claims.AddRange(Permissions.Select(p => new Claim(VaClaimTypes.Permission, p)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName, VaClaimTypes.Name, VaClaimTypes.Role));
    }

    /// <summary>Đường dẫn + query đúng như khách gửi (chưa giải mã %xx) — phần PATH của chuỗi ký.</summary>
    private string RawTarget() =>
        Context.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } raw && raw.StartsWith('/')
            ? raw
            : Request.PathBase + Request.Path + Request.QueryString;

    private async Task<string> ReadBodyAsync()
    {
        if (Request.ContentLength is 0 || !(Request.ContentLength > 0 || Request.Headers.TransferEncoding.Count > 0)) return "";
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var body = await reader.ReadToEndAsync(Context.RequestAborted);
        Request.Body.Position = 0;
        return body;
    }

    private async Task TouchAsync(int credentialId)
    {
        var db = Context.RequestServices.GetRequiredService<OpenApiDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        await db.Credentials.Where(c => c.Id == credentialId).ExecuteUpdateAsync(s => s.SetProperty(c => c.LastUsedAt, now), Context.RequestAborted);
    }
}
