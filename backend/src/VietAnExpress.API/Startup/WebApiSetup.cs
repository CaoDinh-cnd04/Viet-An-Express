using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using VietAnExpress.API.Infrastructure;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Web;

namespace VietAnExpress.API.Startup;

/// <summary>Web API: controller của module, JSON, lỗi ProblemDetails, phiên bản API, giới hạn tần suất, CORS, Swagger.</summary>
internal static class WebApiSetup
{
    public static IServiceCollection AddWebApi(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddControllers()
            .ConfigureApplicationPartManager(parts =>
            {
                foreach (var assembly in ModuleRegistration.ModuleAssemblies)
                    parts.ApplicationParts.Add(new AssemblyPart(assembly));
                // Controller của module là internal → thay provider mặc định (chỉ nhận public).
                var defaultProvider = parts.FeatureProviders.OfType<ControllerFeatureProvider>().FirstOrDefault();
                if (defaultProvider is not null) parts.FeatureProviders.Remove(defaultProvider);
                parts.FeatureProviders.Add(new InternalControllerFeatureProvider());
            })
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
                o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
            })
            .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = InvalidModelState);

        services
            .AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1);
                o.AssumeDefaultVersionWhenUnspecified = true;
                o.ReportApiVersions = true;
                o.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(o =>
            {
                o.GroupNameFormat = "'v'VVV";
                o.SubstituteApiVersionInUrl = true;
            });

        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (context, ct) =>
            {
                // Báo trình duyệt đợi bao lâu (giây còn lại của cửa sổ 1 phút) — frontend đọc để thử lại làm mới phiên.
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                var problem = ProblemDetailsMapper.Create(context.HttpContext, StatusCodes.Status429TooManyRequests,
                    "TOO_MANY_REQUESTS", "Bạn thao tác quá nhanh, vui lòng thử lại sau ít phút");
                await context.HttpContext.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null, "application/problem+json", ct);
            };
            // Văn phòng chung 1 IP (12/11/2026): trước 10 / phút chung mọi cửa kể cả làm mới phiên → 10 người đăng nhập cùng lúc là kẹt,
            // văn phòng ~50 người đang dùng thì refresh bị 429 và văng ra. Nay tách 3 quota; chặn theo tài khoản ở LoginAttemptGuard / OtpStore.
            o.AddPolicy(RateLimitPolicies.Login, http => FixedWindowByIp(http, permitLimit: 60));
            o.AddPolicy(RateLimitPolicies.Otp, http => FixedWindowByIp(http, permitLimit: 60));
            o.AddPolicy(RateLimitPolicies.Refresh, http => FixedWindowByIp(http, permitLimit: 300));
            o.AddPolicy(RateLimitPolicies.PublicTracking, http => FixedWindowByIp(http, permitLimit: 30));
            o.AddPolicy(RateLimitPolicies.PublicContact, http => FixedWindowByIp(http, permitLimit: 3));
            // Ảnh công khai: trang MyTracking tải logo + nền + vài banner — 600 / phút / IP vẫn dư cho cả văn phòng chung 1 IP.
            o.AddPolicy(RateLimitPolicies.PublicImages, http => FixedWindowByIp(http, permitLimit: 600));
            // Chống bắn tải (30/11/2026): giới hạn chung MỌI request, cộng thêm quota riêng ở trên. Đã đăng nhập thì tính theo tài khoản
            // (văn phòng nhiều người chung 1 IP không kẹt nhau), chưa đăng nhập / token sai thì theo IP.
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                var user = UserKey(http);
                return user is null
                    ? FixedWindowByIp(http, permitLimit: GlobalPerIpPerMinute)
                    : RateLimitPartition.GetFixedWindowLimiter("u:" + user,
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = GlobalPerUserPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
            });
        });

        // Body tối đa mặc định 2 MB (trước 30 MB của máy chủ web) — cửa upload lớn hơn đã tự khai [RequestSizeLimit]
        // (import Excel 5 MB, tệp hỗ trợ 11 MB, ảnh thông báo / cấu hình MyTracking 2 MB). IIS chặn trước ở 12 MB (web.config).
        services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = DefaultMaxRequestBodyBytes);
        services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = DefaultMaxRequestBodyBytes);

        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(o => o.AddDefaultPolicy(p => p
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            // Web khác tên miền API: phải mở header này thì trình duyệt mới cho frontend đọc thời gian chờ sau 429.
            .WithExposedHeaders("Retry-After")));

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.ConfigureOptions<ConfigureSwaggerOptions>();
        return services;
    }

    /// <summary>Lỗi đọc body (JSON sai kiểu…) cũng trả cùng định dạng ProblemDetails có "error" + "message".</summary>
    private static IActionResult InvalidModelState(ActionContext context)
    {
        var errors = context.ModelState
            .Where(e => e.Value?.Errors.Count > 0)
            .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => string.IsNullOrEmpty(x.ErrorMessage) ? "Giá trị không hợp lệ" : x.ErrorMessage).ToArray());
        var problem = ProblemDetailsMapper.Create(context.HttpContext, StatusCodes.Status400BadRequest, "INVALID_REQUEST",
            errors.Values.SelectMany(v => v).FirstOrDefault() ?? "Dữ liệu gửi lên không hợp lệ");
        problem.Extensions["errors"] = errors;
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    internal const int GlobalPerUserPerMinute = 1200;
    internal const int GlobalPerIpPerMinute = 600;
    internal const long DefaultMaxRequestBodyBytes = 2 * 1024 * 1024;

    /// <summary>Khóa tài khoản đã đăng nhập: tài khoản chính / tài khoản con / nhân viên Việt An làm thay — mỗi người 1 quota.</summary>
    internal static string? UserKey(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated != true) return null;
        var sub = http.User.FindFirst(VaClaimTypes.Subject)?.Value;
        if (string.IsNullOrEmpty(sub)) return null;
        return $"{sub}|{http.User.FindFirst(VaClaimTypes.StaffId)?.Value}|{http.User.FindFirst(VaClaimTypes.VietAnUserId)?.Value}";
    }

    /// <summary>Giới hạn theo IP trong cửa sổ 1 phút.</summary>
    private static RateLimitPartition<string> FixedWindowByIp(HttpContext http, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
}
