using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using VietAnExpress.Shipments.Printing;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Open API: link trang in nhãn / chứng từ (OPEN_API.md 6.8).</summary>
[Route("open/v1/labels")]
internal sealed class OpenApiLabelsController(TimeProvider clock) : OpenApiControllerBase
{
    [HttpPost]
    [OpenApiEndpoint(OpenApiEndpoints.LabelCreate)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<OpenApiLabelRequest>(ct);
        if (error is not null) return error;
        Ctx.ItemCount = (short)Math.Min(short.MaxValue, body!.BillCodes?.Count ?? 0);
        return From(await Sender.Send(new CreateOpenApiLabelsCommand(Key, body, $"{Request.Scheme}://{Request.Host}"), ct));
    }

    /// <summary>
    /// Trang HTML in ngay — không ký (token đã ký, 30 phút). API mặc định CSP <c>default-src 'none'</c> chặn style / script của trang in
    /// → trang này tự đặt CSP riêng: style inline, ảnh data:, chỉ 2 script trang in theo mã băm (<see cref="OrderDocumentRenderer.ScriptHashes"/>).
    /// </summary>
    [AllowAnonymous]
    [HttpGet("view/{token}")]
    [OpenApiEndpoint(OpenApiEndpoints.LabelView)]
    public async Task<IActionResult> View(string token, CancellationToken ct)
    {
        var ticket = OpenApiLabelToken.Read(HttpContext.RequestServices.GetRequiredService<OpenApiSecrets>(), token, clock.GetUtcNow());
        if (ticket is null) return Page(404, OpenApiResult.NotFound, Message("Link hết hạn hoặc không đúng — gọi lại POST /labels để lấy link mới."));
        // Chạy trang in của portal dưới danh tính khách của token (người dùng hiện tại đọc HttpContext.User).
        HttpContext.User = OpenApiAuthHandler.Principal(ticket.ClientId, ticket.CustomerId, ticket.Account, ticket.Test);
        var html = await Sender.Send(new RenderOpenApiLabelsQuery(ticket), ct);
        return html is null
            ? Page(404, OpenApiResult.NotFound, Message("Không còn đơn nào in được (đơn đã hủy hoặc quá 6 tháng)."))
            : Page(200, OpenApiResult.Success, html);
    }

    private ContentResult Page(int status, OpenApiResult result, string html)
    {
        Ctx.Result = result;
        Response.Headers.ContentSecurityPolicy =
            $"default-src 'none'; style-src 'unsafe-inline'; img-src data: blob:; font-src data:; script-src {string.Join(' ', OrderDocumentRenderer.ScriptHashes)}; " +
            "frame-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        Response.Headers.CacheControl = "no-store";
        return new ContentResult { StatusCode = status, ContentType = "text/html; charset=utf-8", Content = html };
    }

    private static string Message(string text) =>
        $"<!doctype html><html lang=\"vi\"><meta charset=\"utf-8\"><title>Việt An Express</title><body style=\"font:16px sans-serif;padding:32px\">{System.Net.WebUtility.HtmlEncode(text)}</body></html>";
}
