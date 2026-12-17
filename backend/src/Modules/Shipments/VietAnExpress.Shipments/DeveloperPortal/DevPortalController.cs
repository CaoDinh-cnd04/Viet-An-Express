using System.Globalization;
using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Web;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>
/// API của trang dev (dev.vietanexpress.com.vn) — web/docs/API_CONTRACT.md §9.1. Phiên = header X-VA-Dev-Token, môi trường = X-VA-Env (test | live).
/// Đơn / nhãn / hành trình / hủy / giả lập dùng lại use case Open API dưới danh tính tài khoản chính của khách.
/// </summary>
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/developer")]
[Tags("Developer portal")]
[Authorize(AuthenticationSchemes = OpenApiDevAuthHandler.SchemeName)]
internal sealed class DevPortalController(OpenApiDbContext db) : ApiControllerBase
{
    private int ClientId => int.Parse(User.FindFirstValue(OpenApiDevAuthHandler.ClientClaim)!, CultureInfo.InvariantCulture);
    private int CustomerId => int.Parse(User.FindFirstValue(VaClaimTypes.CustomerId)!, CultureInfo.InvariantCulture);
    private bool IsTest => User.FindFirstValue(OpenApiAuthHandler.TestClaim) != "0";

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpPost("auth/login")]
    public async Task<IActionResult> Login([FromBody] DevLoginRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new DevLoginCommand(body, HttpContext.Connection.RemoteIpAddress), ct));

    [HttpPost("auth/password")]
    public async Task<IActionResult> ChangePassword([FromBody] DevChangePasswordRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new ChangeDevPasswordCommand(ClientId, body), ct), "Đã đổi mật khẩu");

    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct) => FromResult(await Sender.Send(new GetDevAccountQuery(ClientId), ct));

    [HttpGet("overview")]
    public async Task<IActionResult> Overview(CancellationToken ct) => OkData(await Sender.Send(new GetDevOverviewQuery(ClientId, IsTest), ct));

    [HttpPost("keys/test/rotate")]
    public async Task<IActionResult> RotateTestKey(CancellationToken ct) =>
        FromResult(await Sender.Send(new RotateDevTestKeyCommand(ClientId), ct), "Đã cấp khóa Sandbox mới — khóa cũ ngừng hoạt động");

    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpPost("keys/reveal")]
    public async Task<IActionResult> RevealSecret([FromBody] DevPasswordRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new RevealDevSecretCommand(ClientId, IsTest, body.Password, HttpContext.Connection.RemoteIpAddress), ct));

    [HttpPost("ips")]
    public async Task<IActionResult> AddIp([FromBody] DevIpRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new AddDevIpCommand(ClientId, body), ct), "Đã lưu IP");

    [HttpDelete("ips")]
    public async Task<IActionResult> RemoveIp([FromQuery] string? cidr, CancellationToken ct) =>
        FromResult(await Sender.Send(new RemoveDevIpCommand(ClientId, cidr), ct), "Đã xóa IP");

    [HttpGet("shipments")]
    public async Task<IActionResult> Shipments(
        [FromQuery] string? q, [FromQuery] string? status, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int page, CancellationToken ct) =>
        OkData(await Sender.Send(new ListDevShipmentsQuery(ClientId, CustomerId, IsTest, q, status, from, to, page), ct));

    [HttpGet("shipments/{id:int}")]
    public async Task<IActionResult> Shipment(int id, CancellationToken ct) =>
        await KeyAsync(ct) is { } key ? Outcome(await Sender.Send(new GetOpenApiShipmentQuery(key, null, id, null), ct)) : EnvClosed();

    [HttpGet("tracking/{billCode}")]
    public async Task<IActionResult> Tracking(string billCode, CancellationToken ct)
    {
        if (await KeyAsync(ct) is not { } key) return EnvClosed();
        var result = await Sender.Send(new GetOpenApiTrackingQuery(key, [billCode]), ct);
        return Outcome(result[0].Outcome);
    }

    [HttpPost("labels")]
    public async Task<IActionResult> Labels([FromBody] OpenApiLabelRequest body, CancellationToken ct) =>
        await KeyAsync(ct) is { } key ? Outcome(await Sender.Send(new CreateOpenApiLabelsCommand(key, body, $"{Request.Scheme}://{Request.Host}"), ct)) : EnvClosed();

    [HttpPost("shipments/{billCode}/cancel")]
    public async Task<IActionResult> Cancel(string billCode, [FromBody] OpenApiCancelRequest body, CancellationToken ct) =>
        await KeyAsync(ct) is { } key ? Outcome(await Sender.Send(new CancelOpenApiShipmentCommand(key, billCode, body), ct)) : EnvClosed();

    [HttpPost("shipments/draft/{id:int}/cancel")]
    public async Task<IActionResult> CancelDraft(int id, [FromBody] OpenApiCancelRequest body, CancellationToken ct) =>
        await KeyAsync(ct) is { } key ? Outcome(await Sender.Send(new CancelOpenApiDraftCommand(key, id, body), ct)) : EnvClosed();

    [HttpPost("sandbox/{billCode}/events")]
    public async Task<IActionResult> SandboxEvent(string billCode, [FromBody] SandboxEventRequest body, CancellationToken ct) =>
        IsTest && await KeyAsync(ct) is { } key ? Outcome(await Sender.Send(new AddSandboxEventCommand(key, billCode, body), ct)) : EnvClosed();

    [HttpGet("logs")]
    public async Task<IActionResult> Logs([FromQuery] bool errors, [FromQuery] DateOnly? date, [FromQuery] string? q, [FromQuery] int page, CancellationToken ct) =>
        OkData(await Sender.Send(new ListDevLogsQuery(ClientId, IsTest, errors, date, q, page), ct));

    [HttpPost("live-request")]
    public async Task<IActionResult> RequestLive([FromBody] DevLiveRequest body, [FromServices] IOpenApiSupportRequests support, CancellationToken ct)
    {
        var account = User.FindFirstValue(VaClaimTypes.Name) ?? "";
        var code = await support.RequestLiveAsync(account, body.Note, ct);
        return code is null ? Problem(DevErrors.NotFound) : OkData(new { requestNo = code }, "Đã gửi yêu cầu — Việt An sẽ liên hệ khi mở môi trường thật");
    }

    /// <summary>
    /// Khóa dùng cho use case Open API — không cần khóa đang dùng (xem / hủy đơn cũ khi khóa đã thu hồi vẫn được), không cần secret.
    /// Môi trường chưa từng được cấp khóa thì từ chối.
    /// </summary>
    private async Task<OpenApiKey?> KeyAsync(CancellationToken ct)
    {
        var isTest = IsTest;
        var c = await db.Clients.AsNoTracking().Where(x => x.Id == ClientId)
            .Select(x => new { x.Id, x.CustomerId, x.Account, x.Status, x.IssueBill, x.RatePerMinute, HasKey = x.Credentials.Any(k => k.IsTest == isTest) })
            .FirstOrDefaultAsync(ct);
        return c is { HasKey: true } ? new OpenApiKey(c.Id, c.CustomerId, c.Account, isTest, c.Status, c.IssueBill, c.RatePerMinute, 0, "", []) : null;
    }

    private IActionResult EnvClosed() => Problem(DevErrors.EnvClosed);

    /// <summary>Kết quả Open API → JSON { code, message, data, errors } với mã HTTP theo mã kết quả.</summary>
    private ObjectResult Outcome(OpenApiOutcome o) =>
        StatusCode(o.Result.Status, new { code = o.Result.Code, message = o.Message, data = o.Data, errors = o.Errors, warnings = o.Warnings });
}
