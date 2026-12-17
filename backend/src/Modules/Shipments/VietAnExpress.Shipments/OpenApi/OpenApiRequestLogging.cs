using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Gắn middleware nhật ký vào đầu pipeline cho mọi request "/open/…" (module không sửa Program.cs).</summary>
internal sealed class OpenApiStartupFilter : IStartupFilter
{
    public const string PathPrefix = "/open";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseWhen(http => http.Request.Path.StartsWithSegments(PathPrefix), branch => branch.UseMiddleware<OpenApiRequestLogMiddleware>());
        next(app);
    };
}

/// <summary>
/// Mỗi request Open API: tạo <see cref="OpenApiRequestContext"/>, trả khung lỗi cho đường dẫn không có / lỗi máy chủ,
/// cuối request ghi 1 dòng dbo.ApiRequestLog (không ghi body). Ghi log lỗi thì chỉ cảnh báo, không làm hỏng response.
/// </summary>
internal sealed class OpenApiRequestLogMiddleware(RequestDelegate next, ILogger<OpenApiRequestLogMiddleware> logger, TimeProvider clock)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var ctx = OpenApiRequestContext.Of(http);
        var started = Stopwatch.GetTimestamp();
        var at = clock.GetUtcNow().UtcDateTime;
        try
        {
            await next(http);
            if (!http.Response.HasStarted && http.Response.StatusCode == StatusCodes.Status404NotFound && ctx.Result is null)
                await OpenApiJson.WriteAsync(http, ctx.Envelope(OpenApiResult.NotFound, "Không có API này — xem web/docs/OPEN_API.md"), 404);
        }
        catch (Exception ex) when (!http.Response.HasStarted)
        {
            logger.LogError(ex, "Open API lỗi {RequestId}", ctx.RequestIdText);
            await OpenApiJson.WriteAsync(http, ctx.Envelope(OpenApiResult.InternalError, "Lỗi máy chủ — thử lại, báo CS kèm requestId nếu lặp lại"), 500);
        }
        finally
        {
            await WriteLogAsync(http, ctx, at, Stopwatch.GetElapsedTime(started));
        }
    }

    private async Task WriteLogAsync(HttpContext http, OpenApiRequestContext ctx, DateTime at, TimeSpan elapsed)
    {
        try
        {
            var status = http.Response.StatusCode;
            var result = ctx.Result ?? FromStatus(status);
            var endpoint = http.GetEndpoint()?.Metadata.GetMetadata<OpenApiEndpointAttribute>()?.Id ?? OpenApiEndpoints.Unknown;
            var db = http.RequestServices.GetRequiredService<OpenApiDbContext>();
            db.RequestLogs.Add(new ApiRequestLog
            {
                RequestId = ctx.RequestId, At = at, ClientId = ctx.Key?.ClientId, IsTest = ctx.Key?.IsTest ?? false,
                EndpointId = endpoint, ResultCodeId = result.Id, HttpStatus = (short)status,
                DurationMs = (int)Math.Min(int.MaxValue, elapsed.TotalMilliseconds),
                ClientIp = IpBytes(http.Connection.RemoteIpAddress),
                ShipmentId = ctx.ShipmentId, ItemCount = ctx.ItemCount, ErrorDetail = ctx.ErrorDetail
            });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không ghi được nhật ký Open API {RequestId}", ctx.RequestIdText);
        }
    }

    /// <summary>IPv4 4 byte (kể cả dạng ::ffff:a.b.c.d), IPv6 16 byte.</summary>
    internal static byte[] IpBytes(System.Net.IPAddress? ip) =>
        ip is null ? [] : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).GetAddressBytes();

    private static OpenApiResult FromStatus(int status) => status switch
    {
        < 400 => OpenApiResult.Success,
        404 => OpenApiResult.NotFound,
        413 => OpenApiResult.PayloadTooLarge,
        429 => OpenApiResult.RateLimited,
        < 500 => OpenApiResult.ValidationError,
        503 => OpenApiResult.ServiceUnavailable,
        _ => OpenApiResult.InternalError
    };
}

/// <summary>Đánh dấu action Open API với mã endpoint ghi nhật ký (bảng dbo.ApiEndpoint).</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class OpenApiEndpointAttribute(byte id) : Attribute
{
    public byte Id { get; } = id;
}
