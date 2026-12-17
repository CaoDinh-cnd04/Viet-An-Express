using Microsoft.AspNetCore.Mvc;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Services;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Open API: kiểm tra kết nối + danh mục (web/docs/OPEN_API.md 6.1–6.4).</summary>
[Route("open/v1")]
internal sealed class OpenApiCatalogController(
    ICustomersApi customers, IServiceHubCatalog catalog, IGeoLookup geo, IRemoteAreaLookup remoteAreas,
    ShipmentsDbContext db, TimeProvider clock) : OpenApiControllerBase
{
    /// <summary>Nước bắt buộc tỉnh / bang (như form tạo đơn và import Excel).</summary>
    private static readonly HashSet<string> StateRequired = new(StringComparer.OrdinalIgnoreCase) { "US", "CA", "AU" };

    [HttpPost("ping")]
    [OpenApiEndpoint(OpenApiEndpoints.Ping)]
    public async Task<IActionResult> Ping(CancellationToken ct)
    {
        var customer = await customers.GetByIdAsync(Key.CustomerId, ct);
        return Success(new
        {
            account = Key.Account + (Key.IsTest ? OpenApiAuthRules.TestSuffix : ""),
            test = Key.IsTest,
            customerName = customer?.CompanyName,
            serverTime = OpenApiRules.Iso(clock.GetUtcNow()),
            issueBillEnabled = Key.IssueBill
        });
    }

    [HttpGet("services")]
    [OpenApiEndpoint(OpenApiEndpoints.Services)]
    public async Task<IActionResult> Services(CancellationToken ct)
    {
        var carriers = await catalog.GetAsync(ct);
        return Success(carriers.Select(c => new
        {
            carrier = c.Carrier,
            hubs = c.Hubs.Select(h => new
            {
                hub = h.Name,
                code = h.Code,
                currency = HubCurrencyRule.For(c.Carrier, h.Name),
                perPackageBill = PackageBills.Applies($"{c.Carrier}|{h.Name}"),
                postalCodeRequired = OpenApiRules.PostalCodeRequired(c.Carrier, h.Name)
            })
        }));
    }

    [HttpGet("countries")]
    [OpenApiEndpoint(OpenApiEndpoints.Countries)]
    public async Task<IActionResult> Countries(CancellationToken ct)
    {
        var countries = LegacyCountryLookup.WithLegacyNames(await geo.GetCountriesAsync(ct), await LegacyCountryLookup.LoadAsync(db, ct));
        return Success(countries.Select(c => new
        {
            code = c.Code, name = c.Name, dialCode = c.DialCode,
            stateRequired = StateRequired.Contains(c.Code), eu = EuCountries.IsEuCountry(c.Code)
        }));
    }

    [HttpGet("postal-codes")]
    [OpenApiEndpoint(OpenApiEndpoints.Postal)]
    public async Task<IActionResult> Postal(string? countryCode, string? postalCode, CancellationToken ct)
    {
        countryCode = countryCode?.Trim().ToUpperInvariant();
        postalCode = postalCode?.Trim();
        if (countryCode is not { Length: 2 }) return Invalid("countryCode", "INVALID_FORMAT", "Mã nước ISO 2 chữ");
        if (string.IsNullOrEmpty(postalCode) || postalCode.Length > 50) return Invalid("postalCode", "REQUIRED", "Bắt buộc, tối đa 50 ký tự");

        var info = await geo.LookupPostalAsync(countryCode, postalCode, ct);
        var places = info is null ? [] : info.Places.Count > 0
            ? info.Places.Select(p => new { city = p.City, state = p.State, stateCode = p.StateCode }).ToList()
            : [new { city = info.City, state = info.State, stateCode = info.StateCode }];
        var remote = await remoteAreas.FindAsync(countryCode, postalCode, places.FirstOrDefault()?.city, ct);
        return Success(new
        {
            postalCode,
            places,
            remoteAreas = remote.Select(r => new { carrier = r.Carrier, tier = r.Tier })
        });
    }
}
