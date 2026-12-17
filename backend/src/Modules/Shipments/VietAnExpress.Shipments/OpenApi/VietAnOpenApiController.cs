using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Web;
using VietAnExpress.Shipments.Contracts;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Quản trị Việt An (vai trò Administrator) bật Open API cho khách, cấp / thu hồi khóa — web/docs/API_CONTRACT.md §9.
/// Giao diện ở CRM (vietan_crm): CRM gọi máy-máy bằng khóa dịch vụ (<see cref="OpenApiCrmAuthHandler"/>); JWT nhân viên portal vẫn nhận.
/// </summary>
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/vietan/open-api/customers/{customerId:long}")]
[Tags("Open API")]
[HasPermission(ShipmentsPermissions.OpenApi)]
[Authorize(AuthenticationSchemes = "Bearer," + OpenApiCrmAuthHandler.SchemeName)]
internal sealed class VietAnOpenApiController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(long customerId, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetOpenApiClientQuery(customerId), ct));

    [HttpPut]
    public async Task<IActionResult> Save(long customerId, [FromBody] SaveOpenApiClientRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new SaveOpenApiClientCommand(customerId, body), ct), "Đã lưu cấu hình Open API");

    [HttpPost("keys")]
    public async Task<IActionResult> Issue(long customerId, [FromBody] IssueOpenApiKeyRequest body, CancellationToken ct) =>
        FromResult(await Sender.Send(new IssueOpenApiKeyCommand(customerId, body.IsTest), ct),
            "Đã cấp khóa — chép secret ngay, sẽ không hiện lại");

    [HttpPost("portal-password")]
    public async Task<IActionResult> PortalPassword(long customerId, CancellationToken ct) =>
        FromResult(await Sender.Send(new SetOpenApiPortalPasswordCommand(customerId), ct),
            "Đã cấp mật khẩu tạm trang dev — gửi khách, khách phải đổi ở lần đăng nhập đầu");

    [HttpDelete("keys/{credentialId:int}")]
    public async Task<IActionResult> Revoke(long customerId, int credentialId, CancellationToken ct) =>
        FromResult(await Sender.Send(new RevokeOpenApiKeyCommand(customerId, credentialId), ct), "Đã thu hồi khóa");
}
