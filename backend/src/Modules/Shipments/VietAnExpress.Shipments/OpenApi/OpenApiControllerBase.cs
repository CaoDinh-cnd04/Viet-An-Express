using System.Text.Json;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Gốc của mọi controller Open API: xác thực chữ ký, trả khung { code, message, requestId, … }.</summary>
[ApiController]
[ApiVersionNeutral]
[Authorize(AuthenticationSchemes = OpenApiAuthHandler.SchemeName)]
[OpenApiExceptionFilter]
[ApiExplorerSettings(IgnoreApi = true)]
internal abstract class OpenApiControllerBase : ControllerBase
{
    protected ISender Sender => HttpContext.RequestServices.GetRequiredService<ISender>();
    protected OpenApiRequestContext Ctx => OpenApiRequestContext.Of(HttpContext);
    protected OpenApiKey Key => Ctx.Key!;

    protected IActionResult Success(object? data, IReadOnlyList<OpenApiFieldError>? warnings = null) =>
        new ObjectResult(Ctx.Envelope(OpenApiResult.Success, "Thành công", data, warnings: warnings)) { StatusCode = 200 };

    protected IActionResult Failure(OpenApiResult result, string message, IReadOnlyList<OpenApiFieldError>? errors = null) =>
        new ObjectResult(Ctx.Envelope(result, message, errors: errors)) { StatusCode = result.Status };

    protected IActionResult Invalid(string field, string code, string message) =>
        Failure(OpenApiResult.ValidationError, "Dữ liệu không hợp lệ", [new OpenApiFieldError(field, code, message)]);

    protected IActionResult From(OpenApiOutcome outcome)
    {
        if (outcome.ShipmentId is { } id) Ctx.ShipmentId = id;
        return outcome.Result == OpenApiResult.Success ? Success(outcome.Data, outcome.Warnings) : Failure(outcome.Result, outcome.Message, outcome.Errors);
    }

    /// <summary>
    /// Đọc body JSON (bước xác thực đã đọc để ký nên body đã được đệm). Không dùng [FromBody]: lỗi JSON phải trả khung INVALID_JSON,
    /// không phải ProblemDetails mặc định của ASP.NET.
    /// </summary>
    protected async Task<(T? Value, IActionResult? Error)> ReadJsonAsync<T>(CancellationToken ct) where T : class
    {
        if (Request.Body.CanSeek) Request.Body.Position = 0;
        try
        {
            var value = await JsonSerializer.DeserializeAsync<T>(Request.Body, OpenApiJson.Options, ct);
            return value is null ? (null, Failure(OpenApiResult.InvalidJson, "Body trống — gửi JSON object")) : (value, null);
        }
        catch (JsonException ex)
        {
            return (null, Failure(OpenApiResult.InvalidJson, "Body không phải JSON hợp lệ" + (ex.Path is { Length: > 1 } path ? $" (tại {path})" : "")));
        }
    }
}

/// <summary>Lỗi chưa bắt trong action → khung INTERNAL_ERROR (không lộ chi tiết lỗi cho khách).</summary>
internal sealed class OpenApiExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var ctx = OpenApiRequestContext.Of(context.HttpContext);
        context.HttpContext.RequestServices.GetRequiredService<ILogger<OpenApiExceptionFilterAttribute>>()
            .LogError(context.Exception, "Open API lỗi {RequestId}", ctx.RequestIdText);
        context.Result = new ObjectResult(ctx.Envelope(OpenApiResult.InternalError, "Lỗi máy chủ — thử lại, báo CS kèm requestId nếu lặp lại")) { StatusCode = 500 };
        context.ExceptionHandled = true;
    }
}
