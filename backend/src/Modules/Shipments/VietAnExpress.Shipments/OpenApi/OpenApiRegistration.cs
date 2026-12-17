using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VietAnExpress.SharedKernel.Persistence;

namespace VietAnExpress.Shipments.OpenApi;

internal static class OpenApiRegistration
{
    /// <summary>Open API (web/docs/OPEN_API.md): database vietan_openapi, xác thực chữ ký, nhật ký request.</summary>
    public static IServiceCollection AddOpenApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OpenApiOptions>().Bind(configuration.GetSection(OpenApiOptions.Section));
        var connection = configuration[$"{OpenApiOptions.Section}:{nameof(OpenApiOptions.ConnectionString)}"];
        if (string.IsNullOrWhiteSpace(connection) && configuration.GetConnectionString(ModuleDatabase.ConnectionStringName) is { } main)
            connection = new SqlConnectionStringBuilder(main) { InitialCatalog = OpenApiOptions.DefaultDatabase }.ConnectionString;
        // Không bật retry của EF: các use case cấp khóa / tạo đơn tự mở transaction.
        services.AddDbContext<OpenApiDbContext>(o => o.UseSqlServer(connection ?? ""));

        services.AddSingleton<OpenApiSecrets>();
        services.AddSingleton<OpenApiRequestGuard>();
        services.AddSingleton<DeveloperPortal.DevLoginGuard>();
        services.AddScoped<OpenApiClientStore>();
        services.AddTransient<IStartupFilter, OpenApiStartupFilter>();
        services.AddHostedService<OpenApiCleanup>();
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, OpenApiAuthHandler>(OpenApiAuthHandler.SchemeName, null)
            .AddScheme<AuthenticationSchemeOptions, OpenApiCrmAuthHandler>(OpenApiCrmAuthHandler.SchemeName, null)
            .AddScheme<AuthenticationSchemeOptions, DeveloperPortal.OpenApiDevAuthHandler>(DeveloperPortal.OpenApiDevAuthHandler.SchemeName, null);
        return services;
    }
}
