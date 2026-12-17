using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Persistence;
using VietAnExpress.Shipments.Contracts;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.Geo.Geoapify;
using VietAnExpress.Shipments.Geo.GeoNames;
using VietAnExpress.Shipments.OpenApi;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Printing;
using VietAnExpress.Shipments.Shared;
using VietAnExpress.Shipments.Tracking;

namespace VietAnExpress.Shipments;

/// <summary>Điểm vào DUY NHẤT (public) của module Shipments.</summary>
public static class ShipmentsModule
{
    public static Assembly Assembly => typeof(ShipmentsModule).Assembly;

    public static IServiceCollection AddShipmentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ShipmentsDbContext>(configuration, ShipmentsDbContext.Schema);
        services.AddScoped<ILegacyBillReader, LegacyBillReader>();
        services.AddScoped<ILegacyOrderNumberAllocator, LegacyOrderNumberAllocator>();
        services.AddScoped<OrderAccess>();
        services.AddScoped<Orders.ICmsAssignedBills, Orders.CmsAssignedBillsReader>();
        // Đơn đã xóa (12/11/2026): lý do xóa ở App_Data/deleted-orders.json, kiểm tra kho đã nhận (dbo.Orders).
        services.AddSingleton<DeletedOrders.IDeletedOrderLog, DeletedOrders.DeletedOrderLog>();
        services.AddScoped<DeletedOrders.IWarehouseOrders, DeletedOrders.WarehouseOrdersReader>();
        services.AddScoped<DeletedOrders.DeletedOrderInfo>();
        services.AddScoped<IShipmentsApi, ShipmentsApi>();
        // Open API cho khách kết nối tạo bill (17/12/2026): database riêng vietan_openapi — backend/docs/OPEN_API_DATABASE.md.
        services.AddOpenApi(configuration);

        // Tra cứu địa lý qua API ngoài (quốc gia + mã điện thoại: world-countries; mã bưu chính: GeoNames; gợi ý địa chỉ: Geoapify)
        // — có cache, timeout ngắn.
        services.AddGeoLookup(configuration);
        // Tra mã HS: API trang tra-hs-code của website (hoặc bảng dbo.Catalog_HsCode — HsLookup:Source).
        services.AddOptions<Catalog.HsLookupOptions>()
            .Bind(configuration.GetSection(Catalog.HsLookupOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<Catalog.IHsWebsiteLookup, Catalog.HsWebsiteLookup>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Catalog.HsLookupOptions>>().Value;
            c.BaseAddress = new Uri(o.WebsiteApiUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("VietAnExpress-Portal/1.0");
            c.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        // Tra danh mục mã Mỹ / Anh: biểu thuế chính thức (hts.usitc.gov, UK Trade Tariff) — URL tuyệt đối từ HsLookupOptions.
        services.AddHttpClient<Catalog.IHsOfficialLookup, Catalog.HsOfficialLookup>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<Catalog.HsLookupOptions>>().Value;
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("VietAnExpress-Portal/1.0");
            c.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });
        services.Configure<CompanyInfo>(configuration.GetSection(CompanyInfo.Section));
        services.AddSingleton<IPermissionProvider, ShipmentsPermissionProvider>();
        services.AddValidatorsFromAssembly(Assembly, includeInternalTypes: true);
        return services;
    }
}

internal static class GeoRegistration
{
    private const string UserAgent = "VietAnExpress-Portal/1.0";

    /// <summary>
    /// Tra cứu địa lý: <see cref="IGeoLookup"/> (điều phối, cache) + nguồn mã bưu chính GeoNames + gợi ý địa chỉ Geoapify
    /// + vùng sâu vùng xa <see cref="IRemoteAreaLookup"/>.
    /// Đổi nguồn mã bưu chính: đăng ký cài đặt khác của <see cref="IPostalCodeProvider"/> ở đây.
    /// </summary>
    public static IServiceCollection AddGeoLookup(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddOptions<GeoNamesOptions>()
            .Bind(configuration.GetSection(GeoNamesOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<IPostalCodeProvider, GeoNamesPostalCodeProvider>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeoNamesOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        services.AddOptions<GeoapifyOptions>()
            .Bind(configuration.GetSection(GeoapifyOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<IAddressSuggestionProvider, GeoapifyAddressProvider>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeoapifyOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Gợi ý mã bưu chính: Geoapify gọi cùng lúc với GeoNames, gộp 2 danh sách (25/11/2026).
        services.AddHttpClient<IPostalCityProvider, GeoapifyPostalCityProvider>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GeoapifyOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Nguồn thứ ba: danh sách mã của DHL (dct.dhl.com, API trang DCT tự gọi, không key) — 25/11/2026.
        services.AddHttpClient<Geo.DhlDct.IDhlPostalLocations, Geo.DhlDct.DhlDctPostalProvider>(c =>
        {
            c.BaseAddress = new Uri("https://dct.dhl.com/");
            c.Timeout = TimeSpan.FromSeconds(6);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        services.AddHttpClient<IGeoLookup, GeoLookupService>(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(6);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Tracking HUB-EZ (chỉ đọc hành trình theo mã hãng của đơn thuộc hub đi HUB-EZ).
        services.AddOptions<HubEzOptions>()
            .Bind(configuration.GetSection(HubEzOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<IHubEzTracking, HubEzTrackingClient>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<HubEzOptions>>().Value;
            c.BaseAddress = new Uri(o.TrackingBaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Tra DHL trực tiếp (bill DHL chưa giao mà Order_Tracking trống / cũ) — key ở Dhl:ApiKeys, trống = tắt.
        services.AddOptions<DhlOptions>()
            .Bind(configuration.GetSection(DhlOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<IDhlTracking, DhlTrackingClient>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<DhlOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Tra SPX Express Singapore (bill LINEX SIN mã "SPXSG…", 25/11/2026 — tạm nối, API công khai spx.sg; Spx:Enabled = false để tắt).
        services.AddOptions<SpxOptions>()
            .Bind(configuration.GetSection(SpxOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<ISpxTracking, SpxTrackingClient>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SpxOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Tra Solid Logistics (Úc, bill đại lý SOLID — Orders.SupplierID 133, 08/12/2026; API Solid cấp miễn phí; Solid:Enabled = false để tắt).
        services.AddOptions<SolidOptions>()
            .Bind(configuration.GetSection(SolidOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<ISolidTracking, SolidTrackingClient>((sp, c) =>
        {
            var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SolidOptions>>().Value;
            c.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
            c.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
            c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        // Hành trình hệ thống cũ: dbo.Orders + dbo.Order_Tracking (chỉ đọc), bổ sung DHL / SPX / Solid trực tiếp khi cần.
        services.AddScoped<OrderTrackingReader>();
        // POD CS tải lên (09/12/2026, App_Data/pod): bọc ngoài cùng — thêm sự kiện "Delivered" và coi là đã giao.
        services.AddSingleton<Pod.IPodLog, Pod.PodLog>();
        services.AddScoped<Pod.PodAccess>();
        services.AddScoped<Pod.PodTrackingDetailWriter>();
        services.AddScoped<IOrderTracking>(sp => new Pod.PodOrderTracking(new SolidOrderTracking(
            new SpxOrderTracking(
                new DhlOrderTracking(
                    sp.GetRequiredService<OrderTrackingReader>(), sp.GetRequiredService<IDhlTracking>(),
                    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<DhlOptions>>(), sp.GetRequiredService<TimeProvider>()),
                sp.GetRequiredService<ISpxTracking>()),
            sp.GetRequiredService<ISolidTracking>()), sp.GetRequiredService<Pod.IPodLog>()));
        // Sổ địa chỉ: người nhận ở bill hệ thống cũ dbo.Orders (chỉ đọc).
        services.AddScoped<AddressBook.ILegacyReceivers, AddressBook.LegacyReceiversReader>();
        services.AddScoped<Catalog.ILegacyCmsInvoices, Catalog.LegacyCmsInvoicesReader>();
        // VSVX: bảng dbo.VungXauVungXa của hệ thống cũ (dùng DbContext → scoped).
        services.AddScoped<IRemoteAreaLookup, RemoteAreaLookup>();
        // Danh mục dịch vụ → hub: dbo.TGroupBaseCode / dbo.TBaseCode của hệ thống cũ (chỉ đọc, cache 10 phút).
        services.AddScoped<Services.IServiceHubCatalog, Services.ServiceHubCatalog>();
        return services;
    }
}

internal sealed class ShipmentsPermissionProvider : IPermissionProvider
{
    private const string Customer = SystemRoles.Customer;

    public IEnumerable<PermissionDefinition> GetPermissions() =>
    [
        new(ShipmentsPermissions.View, "Xem vận đơn", Customer),
        new(ShipmentsPermissions.Create, "Tạo đơn nháp", Customer),
        new(ShipmentsPermissions.Update, "Sửa đơn nháp", Customer),
        new(ShipmentsPermissions.IssueBill, "In & cấp mã vận đơn", Customer)
    ];
}
