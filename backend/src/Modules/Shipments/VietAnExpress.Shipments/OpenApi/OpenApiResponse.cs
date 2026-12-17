using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Lỗi / cảnh báo theo trường (web/docs/OPEN_API.md mục 5.1).</summary>
internal sealed record OpenApiFieldError(
    string Field, string Code, string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Expected = null);

/// <summary>Khung trả lời chung { code, message, requestId, data?, errors?, warnings? }.</summary>
internal sealed record OpenApiEnvelope(
    string Code, string Message, string RequestId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Data = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<OpenApiFieldError>? Errors = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<OpenApiFieldError>? Warnings = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StringToSign = null);

/// <summary>Trạng thái 1 request Open API — middleware tạo, xác thực / controller điền, cuối request ghi ApiRequestLog.</summary>
internal sealed class OpenApiRequestContext
{
    private const string ItemKey = "openapi.ctx";

    public Guid RequestId { get; } = Guid.NewGuid();
    public OpenApiKey? Key { get; set; }
    public OpenApiResult? Result { get; set; }
    public string? ErrorDetail { get; set; }
    public int? ShipmentId { get; set; }
    public short? ItemCount { get; set; }

    /// <summary>Lỗi xác thực chờ trả ở bước challenge.</summary>
    public (OpenApiResult Result, string Message, string? StringToSign, int? RetryAfter)? AuthFailure { get; set; }

    public string RequestIdText => RequestId.ToString("N");

    public static OpenApiRequestContext Of(HttpContext http)
    {
        if (http.Items[ItemKey] is OpenApiRequestContext ctx) return ctx;
        ctx = new OpenApiRequestContext();
        http.Items[ItemKey] = ctx;
        return ctx;
    }

    public OpenApiEnvelope Envelope(OpenApiResult result, string message, object? data = null,
        IReadOnlyList<OpenApiFieldError>? errors = null, IReadOnlyList<OpenApiFieldError>? warnings = null, string? stringToSign = null)
    {
        Result = result;
        if (result != OpenApiResult.Success)
            ErrorDetail = Truncate(errors is { Count: > 0 } ? message + ": " + string.Join("; ", errors.Select(e => $"{e.Field} {e.Code}")) : message);
        return new OpenApiEnvelope(result.Code, message, RequestIdText, data, errors, warnings, stringToSign);
    }

    private static string Truncate(string s) => s.Length <= 1000 ? s : s[..1000];
}

internal static class OpenApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Ghi khung trả lời khi chưa vào controller (lỗi xác thực, đường dẫn không có).</summary>
    public static Task WriteAsync(HttpContext http, OpenApiEnvelope envelope, int status)
    {
        http.Response.StatusCode = status;
        http.Response.ContentType = "application/json; charset=utf-8";
        return http.Response.WriteAsync(JsonSerializer.Serialize(envelope, Options));
    }
}
