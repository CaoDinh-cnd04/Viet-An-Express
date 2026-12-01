using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.Geo.Geoapify;
using VietAnExpress.Shipments.Geo.GeoNames;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

public class GeoParsersTests
{
    [Fact]
    public void Doc_danh_sach_quoc_gia_va_ma_dien_thoai()
    {
        // Rút gọn đúng định dạng REST Countries v3.1
        const string json = """
            [
              { "name": { "common": "Vietnam" }, "cca2": "VN", "idd": { "root": "+8", "suffixes": ["4"] } },
              { "name": { "common": "United States" }, "cca2": "US", "idd": { "root": "+1", "suffixes": ["201", "202", "203"] } },
              { "name": { "common": "Antarctica" }, "cca2": "AQ", "idd": {} },
              { "name": { "common": "" }, "cca2": "XX", "idd": { "root": "+9" } }
            ]
            """;

        var countries = GeoParsers.ParseCountries(JsonDocument.Parse(json));

        Assert.Equal(["AQ", "US", "VN"], countries.Select(c => c.Code));   // sắp theo tên, bỏ dòng thiếu tên
        Assert.Equal("+84", countries.Single(c => c.Code == "VN").DialCode); // 1 suffix → mã đầy đủ
        Assert.Equal("+1", countries.Single(c => c.Code == "US").DialCode);  // nhiều suffix (mã vùng) → chỉ root
        Assert.Null(countries.Single(c => c.Code == "AQ").DialCode);
    }

    [Theory]
    [InlineData("us", " sw1a   1aa ", "US", "SW1A 1AA")]
    [InlineData(" gb ", "h3z2y7", "GB", "H3Z2Y7")]
    public void Chuan_hoa_ma_buu_chinh(string country, string postal, string cc, string expected) =>
        Assert.Equal((cc, expected), GeoParsers.NormalizePostal(country, postal));

    [Theory]
    [InlineData("USA")]
    [InlineData("U1")]
    public void Ma_nuoc_sai_thi_bo(string country) => Assert.Null(GeoParsers.NormalizePostal(country, "10002"));

    [Theory]
    [InlineData("US", "10002", new[] { "10002" })]
    [InlineData("GB", "SW1A 1AA", new[] { "SW1A 1AA", "SW1A" })]
    [InlineData("GB", "SW1A1AA", new[] { "SW1A1AA", "SW1A" })]
    [InlineData("CA", "H0H0H0", new[] { "H0H0H0", "H0H" })]
    [InlineData("CA", "H0H 0H0", new[] { "H0H 0H0", "H0H" })]
    [InlineData("JP", "100-0001", new[] { "100-0001" })]
    [InlineData("CN", "518057", new[] { "518057", "518000" })]
    [InlineData("CN", "100101", new[] { "100101", "100100", "100000" })]
    [InlineData("CN", "518000", new[] { "518000" })]
    [InlineData("CN", "201203", new[] { "201203", "201200", "201000", "200000" })]
    public void Thu_ma_day_du_roi_phan_dau(string country, string postal, string[] expected) =>
        Assert.Equal(expected, GeoParsers.PostalCandidates(country, postal));
}

public class GeoNamesParserTests
{
    [Fact]
    public void Doc_ket_qua_postalCodeLookupJSON()
    {
        // Rút gọn đúng phản hồi thật của GeoNames cho US/10002
        const string json = """
            { "postalcodes": [ { "adminCode2": "061", "adminCode1": "NY", "adminName2": "New York", "lng": -73.98,
                                 "countryCode": "US", "postalcode": "10002", "adminName1": "New York", "placeName": "New York", "lat": 40.71 } ] }
            """;

        var info = GeoNamesParser.Postal(JsonDocument.Parse(json), "US", "10002")!;
        Assert.Equal(new PostalInfo("US", "10002", "New York", "New York", "NY") { Places = info.Places }, info);
        Assert.Equal([new PostalPlace("New York", "New York", "NY", null)], info.Places);
        Assert.Null(GeoNamesParser.Postal(JsonDocument.Parse("""{ "postalcodes": [] }"""), "US", "00000"));
        Assert.Null(GeoNamesParser.Postal(JsonDocument.Parse("[]"), "US", "00000"));
    }

    [Fact]
    public void Singapore_khong_co_bang_van_doc_duoc()
    {
        var info = GeoNamesParser.Postal(JsonDocument.Parse("""{ "postalcodes": [ { "countryCode": "SG", "postalcode": "238859", "placeName": "Orchard Road" } ] }"""), "SG", "238859")!;
        // 18/11/2026: thành phố "Singapore", tên đường thành khu vực (trước điền tên đường vào ô Thành phố).
        Assert.Equal(("Singapore", (string?)null, (string?)null), (info.City, info.State, info.StateCode));
        Assert.Equal("Orchard Road", info.Places.Single().Area);
    }

    [Fact]
    public void Mexico_lay_dung_truong_GeoNames_colonia_va_quan_thanh_khu_vuc()
    {
        // Rút gọn phản hồi thật của GeoNames cho MX/16090: 4 colonia cùng thuộc Ciudad de México (quận Xochimilco)
        const string json = """
            { "postalcodes": [
              { "placeName": "Barrio San Pedro", "adminName1": "Distrito Federal", "adminCode1": "DIF", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" },
              { "placeName": "Barrio Xaltocan", "adminName1": "Distrito Federal", "adminCode1": "DIF", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" },
              { "placeName": "Caltongo", "adminName1": "Distrito Federal", "adminCode1": "DIF", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" } ] }
            """;
        var info = GeoNamesParser.Postal(JsonDocument.Parse(json), "MX", "16090")!;

        // Đúng nguyên trường GeoNames: adminName2 (municipio) / adminName1 / placeName (colonia)
        Assert.Equal(("Xochimilco", "Distrito Federal"), (info.City, info.State));
        Assert.Equal(["Barrio San Pedro", "Barrio Xaltocan", "Caltongo"], info.Places.Select(p => p.Area));
        Assert.All(info.Places, p => Assert.Equal("Xochimilco", p.City));
    }

    [Fact]
    public void Mexico_bang_khac_giu_thanh_pho_kem_quan_vao_khu_vuc()
    {
        const string json = """
            { "postalcodes": [ { "placeName": "Ciudad Granja", "adminName1": "Jalisco", "adminName2": "Zapopan", "adminName3": "Zapopan" },
                               { "placeName": "Americana", "adminName1": "Jalisco", "adminName2": "Guadalajara", "adminName3": "Guadalajara" } ] }
            """;
        var info = GeoNamesParser.Postal(JsonDocument.Parse(json), "MX", "45010")!;
        Assert.Equal(["Zapopan", "Guadalajara"], info.Places.Select(p => p.City));
        Assert.Equal(["Ciudad Granja", "Americana"], info.Places.Select(p => p.Area));
    }

    [Fact]
    public void An_Do_thanh_pho_lay_adminName2_Delhi_lay_adminName3()
    {
        // Dữ liệu GeoNames thật 20/11/2026: adminName3 là huyện / phường / "NA" → thành phố đúng ở adminName2; Delhi ngược lại.
        const string json = """
            { "postalcodes": [
              { "placeName": "Mannady (Chennai)", "adminName1": "Tamil Nadu", "adminName2": "Chennai", "adminName3": "Tondiarpet Fort St George" },
              { "placeName": "Gurgaon Sector 17", "adminName1": "Haryana", "adminName2": "Gurgaon", "adminName3": "Sector-17" },
              { "placeName": "Vasanthanagar", "adminName1": "Karnataka", "adminName2": "Bengaluru", "adminName3": "NA" },
              { "placeName": "Saket (South Delhi)", "adminName1": "Delhi", "adminName2": "South Delhi", "adminName3": "New Delhi" },
              { "placeName": "Delhi GPO", "adminName1": "Delhi", "adminName2": "North Delhi", "adminName3": "NA" } ] }
            """;
        var places = GeoNamesParser.Postal(JsonDocument.Parse(json), "IN", "600001")!.Places;
        Assert.Equal(["Chennai", "Gurgaon", "Bengaluru", "New Delhi", "North Delhi"], places.Select(p => p.City));
        Assert.Equal("Mannady (Chennai)", places[0].Area);
    }

    [Fact]
    public void An_Do_khong_co_adminName3_thi_lay_adminName2()
    {
        const string json = """
            { "postalcodes": [ { "placeName": "Connaught Place", "adminName1": "Delhi", "adminName2": "Central Delhi" } ] }
            """;
        Assert.Equal(new PostalPlace("Central Delhi", "Delhi", null, "Connaught Place"), GeoNamesParser.Postal(JsonDocument.Parse(json), "IN", "110001")!.Places.Single());
    }

    [Fact]
    public void Ma_gom_nhieu_thanh_pho_tra_du_danh_sach_bo_dong_trung()
    {
        // FR/01000 gồm 2 xã khác nhau; GeoNames hay trả trùng dòng (CA/M5V: 30 dòng "Toronto")
        const string json = """
            { "postalcodes": [
              { "placeName": "Bourg-en-Bresse", "adminName1": "Auvergne-Rhône-Alpes", "adminCode1": "84" },
              { "placeName": "Saint-Denis-lès-Bourg", "adminName1": "Auvergne-Rhône-Alpes", "adminCode1": "84" },
              { "placeName": "Bourg-en-Bresse", "adminName1": "Auvergne-Rhône-Alpes", "adminCode1": "84" } ] }
            """;
        var info = GeoNamesParser.Postal(JsonDocument.Parse(json), "FR", "01000")!;

        Assert.Equal("Bourg-en-Bresse", info.City);
        Assert.Equal(["Bourg-en-Bresse", "Saint-Denis-lès-Bourg"], info.Places.Select(p => p.City));
        Assert.All(info.Places, p => Assert.Null(p.Area));
    }

    [Fact]
    public void Doc_goi_y_postalCodeSearchJSON()
    {
        const string json = """
            { "postalCodes": [
              { "postalCode": "16090", "placeName": "Caltongo", "adminName1": "Distrito Federal", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" },
              { "postalCode": "16095", "placeName": "Delegación Política Xochimilco", "adminName1": "Distrito Federal", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" },
              { "postalCode": "16090", "placeName": "Caltongo", "adminName1": "Distrito Federal", "adminName2": "Xochimilco", "adminName3": "Ciudad de México" } ] }
            """;
        Assert.Equal(
            [new PostalSuggestion("16090", "Xochimilco", "Distrito Federal", null, "Caltongo"),
             new PostalSuggestion("16095", "Xochimilco", "Distrito Federal", null, "Delegación Política Xochimilco")],
            GeoNamesParser.Suggestions(JsonDocument.Parse(json), "MX"));
    }

    [Fact]
    public void Goi_y_ma_go_du_them_cac_cap_hanh_chinh()
    {
        const string nz = """
            { "postalCodes": [ { "postalCode": "0604", "placeName": "Huia", "adminName1": "Auckland", "adminCode1": "E7" } ] }
            """;
        Assert.Equal(
            [new PostalSuggestion("0604", "Huia", "Auckland", "E7", null), new PostalSuggestion("0604", "Auckland", "Auckland", "E7", null)],
            GeoNamesParser.Suggestions(JsonDocument.Parse(nz), "NZ", "0604"));

        const string au = """
            { "postalCodes": [
              { "postalCode": "2000", "placeName": "Haymarket", "adminName1": "New South Wales", "adminName2": "Sydney" },
              { "postalCode": "2000", "placeName": "The Rocks", "adminName1": "New South Wales", "adminName2": "Sydney" },
              { "postalCode": "2001", "placeName": "Sydney", "adminName1": "New South Wales", "adminName2": "Sydney" } ] }
            """;
        Assert.Equal(
            ["2000 Haymarket", "2000 The Rocks", "2000 Sydney", "2000 New South Wales", "2001 Sydney"],
            GeoNamesParser.Suggestions(JsonDocument.Parse(au), "AU", "2000").Select(s => $"{s.PostalCode} {s.City}"));

        // Gõ dở (chưa đủ mã) → không thêm
        Assert.Equal(3, GeoNamesParser.Suggestions(JsonDocument.Parse(au), "AU", "200").Count);
    }

    [Fact]
    public void Doc_loi_GeoNames()
    {
        Assert.Equal("user does not exist.", GeoNamesParser.Error(JsonDocument.Parse("""{ "status": { "message": "user does not exist.", "value": 10 } }""")));
        Assert.Null(GeoNamesParser.Error(JsonDocument.Parse("""{ "postalcodes": [] }""")));
    }
}

internal sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public int Calls { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(respond(request));
    }

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}

public class GeoNamesPostalCodeProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GeoNamesPostalCodeProvider Provider(FakeHandler handler, string username = "vietanexpress") =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://secure.geonames.org/") },
            Options.Create(new GeoNamesOptions { Username = username }), NullLogger<GeoNamesPostalCodeProvider>.Instance);

    [Fact]
    public async Task Goi_dung_endpoint_va_tham_so()
    {
        var handler = new FakeHandler(req =>
        {
            Assert.Equal("https://secure.geonames.org/postalCodeLookupJSON?postalcode=SW1A%201AA&country=GB&maxRows=100&username=vietanexpress",
                req.RequestUri!.AbsoluteUri);
            return FakeHandler.Json("""{ "postalcodes": [ { "placeName": "London", "adminName1": "England", "adminCode1": "ENG" } ] }""");
        });

        var result = await Provider(handler).LookupAsync("GB", "SW1A 1AA", Ct);

        Assert.Equal(PostalLookupStatus.Found, result.Status);
        Assert.Equal("London", result.Info!.City);
    }

    [Fact]
    public async Task Khong_co_du_lieu_la_NotFound() =>
        Assert.Equal(PostalLookupStatus.NotFound,
            (await Provider(new FakeHandler(_ => FakeHandler.Json("""{ "postalcodes": [] }"""))).LookupAsync("VN", "700000", Ct)).Status);

    [Theory]
    [InlineData("""{ "status": { "message": "the daily limit of 20000 credits has been exceeded", "value": 18 } }""", HttpStatusCode.OK)]
    [InlineData("{}", HttpStatusCode.ServiceUnavailable)]
    [InlineData("not json", HttpStatusCode.OK)]
    public async Task Loi_tai_khoan_het_luot_hoac_may_chu_loi_la_Unavailable(string body, HttpStatusCode status) =>
        Assert.Equal(PostalLookupStatus.Unavailable,
            (await Provider(new FakeHandler(_ => FakeHandler.Json(body, status))).LookupAsync("US", "10002", Ct)).Status);

    [Fact]
    public async Task Chua_cau_hinh_tai_khoan_thi_khong_goi_ra_ngoai()
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("không được gọi"));

        Assert.Equal(PostalLookupStatus.Unavailable, (await Provider(handler, username: " ").LookupAsync("US", "10002", Ct)).Status);
        Assert.Equal(0, handler.Calls);
    }
}

public class GeoLookupServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Nguồn mã bưu chính giả: trả theo bảng, ghi lại các mã đã hỏi.</summary>
    private sealed class FakeProvider(Func<string, PostalLookupResult> respond, Func<string, PostalSearchResult>? search = null) : IPostalCodeProvider
    {
        public List<string> Asked { get; } = [];
        public List<string> Searched { get; } = [];

        public Task<PostalLookupResult> LookupAsync(string countryCode, string postalCode, CancellationToken cancellationToken)
        {
            Asked.Add($"{countryCode}/{postalCode}");
            return Task.FromResult(respond(postalCode));
        }

        public Task<PostalSearchResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken)
        {
            Searched.Add($"{countryCode}/{prefix}");
            return Task.FromResult(search?.Invoke(prefix) ?? new PostalSearchResult(true, []));
        }
    }

    private static PostalLookupResult Found(string city) => PostalLookupResult.Found(new PostalInfo("XX", "?", city, null, null));

    /// <summary>Nguồn gợi ý địa chỉ giả: trả theo hàm, ghi lại các lần hỏi.</summary>
    private sealed class FakeAddressProvider(Func<string, AddressSuggestionResult> respond) : IAddressSuggestionProvider
    {
        public List<string> Asked { get; } = [];

        public Task<AddressSuggestionResult> SuggestAsync(string countryCode, string query, CancellationToken cancellationToken)
        {
            Asked.Add($"{countryCode}/{query}");
            return Task.FromResult(respond(query));
        }
    }

    /// <summary>Nguồn thứ hai giả (Geoapify): trả theo hàm, ghi lại chữ đã tìm.</summary>
    private sealed class FakeCityProvider(Func<string, PostalCitiesResult> respond) : IPostalCityProvider
    {
        public List<string> Asked { get; } = [];

        public Task<PostalCitiesResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken)
        {
            lock (Asked) Asked.Add($"{countryCode}/{prefix}");
            return Task.FromResult(respond(prefix));
        }
    }

    private static GeoLookupService Service(IPostalCodeProvider provider, IAddressSuggestionProvider? addresses = null, IPostalCityProvider? cities = null,
        VietAnExpress.Shipments.Geo.DhlDct.IDhlPostalLocations? dhl = null) =>
        new(new HttpClient(new FakeHandler(_ => throw new HttpRequestException("mất mạng"))), provider,
            addresses ?? new FakeAddressProvider(_ => AddressSuggestionResult.Unavailable),
            cities ?? new FakeCityProvider(_ => PostalCitiesResult.Unavailable),
            new MemoryCache(new MemoryCacheOptions()), NullLogger<GeoLookupService>.Instance, dhl);

    /// <summary>Nguồn thứ ba giả (DHL dct.dhl.com).</summary>
    private sealed class FakeDhl(params (string Code, string City)[] rows) : VietAnExpress.Shipments.Geo.DhlDct.IDhlPostalLocations
    {
        public Task<VietAnExpress.Shipments.Geo.DhlDct.DhlPostalResult> SearchAsync(string countryCode, string prefix, CancellationToken cancellationToken) =>
            Task.FromResult(new VietAnExpress.Shipments.Geo.DhlDct.DhlPostalResult(true,
                rows.Select(r => new VietAnExpress.Shipments.Geo.DhlDct.DhlPostalLocation(r.Code, r.City)).ToList()));
    }

    [Fact]
    public async Task Them_dong_DHL_sau_2_nguon_kia_bo_dong_trung()
    {
        // 13630: GeoNames "Cawang" (phường), Geoapify "Jakarta Timur", DHL "JAKARTA TIMUR, KRAMATJATI" → trùng Jakarta Timur, bỏ.
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true,
            [new PostalSuggestion("13630", "Cawang", "Jakarta", "04", null)]));
        var items = await Service(provider, cities: new FakeCityProvider(_ => Cities(("13630", "Jakarta Timur", null))),
            dhl: new FakeDhl(("13630", "JAKARTA TIMUR, KRAMATJATI"))).SearchPostalAsync("ID", "1363", Ct);
        Assert.Equal(["13630 Cawang", "13630 Jakarta Timur"], items.Select(i => $"{i.PostalCode} {i.City}"));
        Assert.Equal("Kramatjati", items[1].Area); // dòng DHL giữ, dòng Geoapify trùng bỏ

        // Thứ tự GeoNames → DHL → Geoapify (25/11/2026).
        var us = await Service(new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true,
                [new PostalSuggestion("90046", "Los Angeles", "California", "CA", null)])),
            cities: new FakeCityProvider(_ => Cities(("90046", "West Hollywood", "California"), ("90040", "Commerce", "California"))),
            dhl: new FakeDhl(("90046", "LOS ANGELES"), ("90046", "W HOLLYWOOD"), ("90040", "COMMERCE")))
            .SearchPostalAsync("US", "9004", Ct);
        Assert.Equal(["90046 Los Angeles", "90046 W Hollywood", "90046 West Hollywood", "90040 Commerce"], us.Select(i => $"{i.PostalCode} {i.City}"));

        // Geoapify không có → dòng DHL: thành phố + khu vực, tỉnh theo dòng GeoNames cùng mã.
        var onlyDhl = await Service(provider, dhl: new FakeDhl(("13630", "JAKARTA TIMUR, KRAMATJATI"), ("13640", "JAKARTA TIMUR")))
            .SearchPostalAsync("ID", "1363", Ct);
        Assert.Equal([new PostalSuggestion("13630", "Cawang", "Jakarta", "04", null), new PostalSuggestion("13630", "Jakarta Timur", "Jakarta", "04", "Kramatjati")],
            onlyDhl);
    }

    [Fact]
    public async Task DHL_Trung_Quoc_bo_duoi_Shi_va_NZ_hien_cac_suburb()
    {
        var cn = await Service(new FakeProvider(_ => PostalLookupResult.NotFound), dhl: new FakeDhl(("518057", "SHENZHEN SHI"), ("518057", "SHENZHEN")))
            .SearchPostalAsync("CN", "518057", Ct);
        Assert.Contains(cn, i => i is { PostalCode: "518057", City: "Shenzhen" });
        Assert.Single(cn, i => i.City == "Shenzhen" && i.PostalCode == "518057");

        var nz = await Service(new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true,
                [new PostalSuggestion("0604", "Huia", "Auckland", "E7", null)])),
            dhl: new FakeDhl(("0604", "AUCKLAND"), ("0604", "HUIA"), ("0604", "GLEN EDEN"), ("0604", "GLEN EDEN, AUCKLAND")))
            .SearchPostalAsync("NZ", "0604", Ct);
        Assert.Equal(["Huia", "Auckland", "Glen Eden"], nz.Select(i => i.City));
    }

    [Fact]
    public void Doc_ket_qua_DHL_DCT()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("""
            {"count":1,"errorCode":null,"errorMessage":null,"postalLocationList":{"postalLocation":[{"cityName":"JAKARTA TIMUR, KRAMATJATI","postcode":"13630","suburbName":null}]}}
            """);
        var result = VietAnExpress.Shipments.Geo.DhlDct.DhlDctPostalProvider.Parse(doc);
        Assert.True(result.Available);
        Assert.Equal([new VietAnExpress.Shipments.Geo.DhlDct.DhlPostalLocation("13630", "JAKARTA TIMUR, KRAMATJATI")], result.Items);
        using var error = System.Text.Json.JsonDocument.Parse("""{"errorCode":"E01","errorMessage":"x"}""");
        Assert.False(VietAnExpress.Shipments.Geo.DhlDct.DhlDctPostalProvider.Parse(error).Available);
    }

    private static PostalCitiesResult Cities(params (string Code, string City, string? State)[] rows) =>
        new(true, rows.Select(r => new PostalCity(r.City, r.State, null, r.Code)).ToList());

    [Fact]
    public async Task Indonesia_goi_y_GeoNames_truoc_dong_thanh_pho_Geoapify_sau_moi_ma()
    {
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true,
        [
            new PostalSuggestion("40111", "Braga", null, null, null),
            new PostalSuggestion("40111", "Merdeka", null, null, null),
            new PostalSuggestion("40112", "Citarum", null, null, null)
        ]));
        var cities = new FakeCityProvider(_ => Cities(("40111", "Bandung City", "West Java"), ("40112", "Bandung City", "West Java")));

        var geo = Service(provider, cities: cities);
        var items = await geo.SearchPostalAsync("ID", "4011", Ct);
        await geo.SearchPostalAsync("ID", "4011", Ct);

        Assert.Equal(["40111 Braga", "40111 Merdeka", "40111 Bandung", "40112 Citarum", "40112 Bandung"], items.Select(i => $"{i.PostalCode} {i.City}"));
        Assert.Equal("West Java", items[2].State);
        Assert.Equal(["ID/4011"], cities.Asked); // 1 lượt Geoapify mỗi chữ gõ, lần sau lấy cache
        Assert.Equal(["ID/4011"], provider.Searched);
    }

    [Fact]
    public async Task My_go_do_hien_ca_2_nguon_ma_chi_Geoapify_co_them_cuoi()
    {
        // Gõ "9004": GeoNames 90046 chỉ "Los Angeles" (tên chính USPS); Geoapify có 90046 West Hollywood và 90040 Commerce.
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true,
            [new PostalSuggestion("90045", "Los Angeles", "California", "CA", null), new PostalSuggestion("90046", "Los Angeles", "California", "CA", null)]));
        var cities = new FakeCityProvider(_ => Cities(("90045", "Los Angeles", "California"), ("90046", "West Hollywood", "California"),
            ("90040", "Commerce", "California"), ("91001", "Altadena", "California")));
        var items = await Service(provider, cities: cities).SearchPostalAsync("US", "9004", Ct);
        Assert.Equal(["90045 Los Angeles", "90046 Los Angeles", "90046 West Hollywood", "90040 Commerce"], items.Select(i => $"{i.PostalCode} {i.City}"));
    }

    [Fact]
    public async Task GeoNames_khong_co_ma_thi_lay_dong_Geoapify()
    {
        var cities = new FakeCityProvider(_ => Cities(("200040", "Jing'an District", "Shanghai")));
        var items = await Service(new FakeProvider(_ => PostalLookupResult.NotFound), cities: cities).SearchPostalAsync("CN", "200040", Ct);
        Assert.Equal([new PostalSuggestion("200040", "Shanghai", "Shanghai", null, null)], items);
    }

    [Fact]
    public async Task Trung_Quoc_GeoNames_thieu_ma_thi_lay_thanh_pho_theo_ma_goc()
    {
        // 518057: GeoNames không có, Geoapify chỉ có quận "Nanshan District" (bỏ) → thành phố theo mã gốc 518000 Shenzhen.
        var shenzhen = PostalLookupResult.Found(new PostalInfo("CN", "518000", "Shenzhen", "Guangdong", "30")
            { Places = [new PostalPlace("Shenzhen", "Guangdong", "30", null)] });
        var provider = new FakeProvider(code => code == "518000" ? shenzhen : PostalLookupResult.NotFound);
        var cities = new FakeCityProvider(_ => Cities(("518057", "Nanshan District", "Guangdong")));
        var items = await Service(provider, cities: cities).SearchPostalAsync("CN", "518057", Ct);
        Assert.Equal([new PostalSuggestion("518057", "Shenzhen", "Guangdong", "30", null)], items);
    }

    [Fact]
    public async Task Mot_nguon_loi_van_tra_nguon_con_lai()
    {
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true, [new PostalSuggestion("40111", "Braga", null, null, null)]));
        var down = Service(provider, cities: new FakeCityProvider(_ => PostalCitiesResult.Unavailable));
        Assert.Equal(["Braga"], (await down.SearchPostalAsync("ID", "40111", Ct)).Select(i => i.City));

        var geoNamesDown = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(false, []));
        var onlySecond = Service(geoNamesDown, cities: new FakeCityProvider(_ => Cities(("40111", "Bandung City", "West Java"))));
        Assert.Equal(["Bandung"], (await onlySecond.SearchPostalAsync("ID", "40111", Ct)).Select(i => i.City));
    }

    [Fact]
    public async Task Goi_y_ma_buu_chinh_chuan_hoa_va_cache()
    {
        var hit = new PostalSuggestion("16090", "Xochimilco", "Distrito Federal", "09", "Caltongo");
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => new PostalSearchResult(true, [hit]));
        var geo = Service(provider);

        Assert.Equal([hit], await geo.SearchPostalAsync("mx", " 1609 ", Ct));
        Assert.Equal([hit], await geo.SearchPostalAsync("MX", "1609", Ct));
        Assert.Equal(["MX/1609"], provider.Searched); // lần 2 lấy từ cache
        Assert.Empty(await geo.SearchPostalAsync("MX", "1", Ct)); // quá ngắn
    }

    [Fact]
    public async Task Goi_y_khong_co_ma_bat_dau_nhu_vay_thi_tra_dung_ma()
    {
        var info = new PostalInfo("GB", "SW1A", "London", "England", "ENG") { Places = [new PostalPlace("London", "England", "ENG", null)] };
        var provider = new FakeProvider(postal => postal == "SW1A" ? PostalLookupResult.Found(info) : PostalLookupResult.NotFound);

        var items = await Service(provider).SearchPostalAsync("GB", "SW1A 1AA", Ct);

        Assert.Equal([new PostalSuggestion("SW1A 1AA", "London", "England", "ENG", null)], items);
    }

    [Fact]
    public async Task Goi_y_nguon_loi_thi_rong_khong_cache()
    {
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound, _ => PostalSearchResult.Unavailable);
        var geo = Service(provider);
        Assert.Empty(await geo.SearchPostalAsync("US", "1000", Ct));
        Assert.Empty(await geo.SearchPostalAsync("US", "1000", Ct));
        Assert.Equal(2, provider.Searched.Count);
    }

    private static readonly AddressSuggestion Austin = new("123 Main St, Austin, TX 78701", "123 Main St", "Austin", "Texas", "TX", "78701", "US");

    [Fact]
    public async Task Goi_y_dia_chi_chuan_hoa_chu_go_va_cache()
    {
        var addresses = new FakeAddressProvider(_ => AddressSuggestionResult.Found([Austin]));
        var geo = Service(new FakeProvider(_ => PostalLookupResult.NotFound), addresses);

        var first = await geo.SuggestAddressesAsync("us", "  123   Main St ", Ct);
        var second = await geo.SuggestAddressesAsync("US", "123 main st", Ct);

        Assert.Equal([Austin], first);
        Assert.Equal(first, second);
        Assert.Equal(["US/123 Main St"], addresses.Asked); // lần 2 (khác hoa thường) lấy từ cache
    }

    [Theory]
    [InlineData("USA", "123 Main St")]
    [InlineData("US", "12")]
    [InlineData("US", "   ")]
    public async Task Goi_y_dia_chi_chu_qua_ngan_hoac_sai_nuoc_thi_khong_hoi(string country, string query)
    {
        var addresses = new FakeAddressProvider(_ => throw new InvalidOperationException("không được gọi"));
        Assert.Empty(await Service(new FakeProvider(_ => PostalLookupResult.NotFound), addresses).SuggestAddressesAsync(country, query, Ct));
        Assert.Empty(addresses.Asked);
    }

    [Fact]
    public async Task Goi_y_dia_chi_ghep_ma_buu_chinh_khong_co_ket_qua_thi_tim_lai_khong_ma()
    {
        var addresses = new FakeAddressProvider(q => AddressSuggestionResult.Found(q.EndsWith("0604") ? [] : [Austin]));
        var geo = Service(new FakeProvider(_ => PostalLookupResult.NotFound), addresses);

        Assert.Equal([Austin], await geo.SuggestAddressesAsync("NZ", "70 Park Road", Ct, " 0604 "));
        Assert.Equal(["NZ/70 Park Road 0604", "NZ/70 Park Road"], addresses.Asked);
    }

    [Fact]
    public async Task Goi_y_dia_chi_ghep_ma_buu_chinh_co_ket_qua_thi_dung_luon()
    {
        var addresses = new FakeAddressProvider(_ => AddressSuggestionResult.Found([Austin]));
        var geo = Service(new FakeProvider(_ => PostalLookupResult.NotFound), addresses);

        Assert.Equal([Austin], await geo.SuggestAddressesAsync("US", "123 Main St", Ct, "78701"));
        Assert.Equal(["US/123 Main St 78701"], addresses.Asked);
    }

    [Fact]
    public async Task Goi_y_dia_chi_nguon_loi_thi_khong_cache()
    {
        var addresses = new FakeAddressProvider(_ => AddressSuggestionResult.Unavailable);
        var geo = Service(new FakeProvider(_ => PostalLookupResult.NotFound), addresses);

        Assert.Empty(await geo.SuggestAddressesAsync("US", "123 Main", Ct));
        Assert.Empty(await geo.SuggestAddressesAsync("US", "123 Main", Ct));
        Assert.Equal(2, addresses.Asked.Count);
    }

    [Fact]
    public async Task Chuan_hoa_roi_hoi_nguon_va_cache_lai()
    {
        var provider = new FakeProvider(_ => Found("New York"));
        var geo = Service(provider);

        var first = await geo.LookupPostalAsync("us", " 10002 ", Ct);
        var second = await geo.LookupPostalAsync("US", "10002", Ct);

        Assert.Equal("New York", first!.City);
        Assert.Equal("10002", first.PostalCode);
        Assert.Equal(first, second);
        Assert.Equal(["US/10002"], provider.Asked); // lần 2 lấy từ cache
    }

    [Fact]
    public async Task Ma_day_du_khong_co_thi_thu_phan_dau()
    {
        var provider = new FakeProvider(postal => postal == "SW1A" ? Found("London") : PostalLookupResult.NotFound);

        var info = await Service(provider).LookupPostalAsync("gb", "sw1a  1aa", Ct);

        Assert.Equal("London", info!.City);
        Assert.Equal("SW1A 1AA", info.PostalCode); // giữ mã khách gõ
        Assert.Equal(["GB/SW1A 1AA", "GB/SW1A"], provider.Asked);
    }

    [Fact]
    public async Task Khong_tim_thay_thi_cache_khong_hoi_lai()
    {
        var provider = new FakeProvider(_ => PostalLookupResult.NotFound);
        var geo = Service(provider);

        Assert.Null(await geo.LookupPostalAsync("VN", "700000", Ct));
        Assert.Null(await geo.LookupPostalAsync("VN", "700000", Ct));
        Assert.Single(provider.Asked);
    }

    [Fact]
    public async Task Nguon_loi_thi_khong_cache_lan_sau_thu_lai()
    {
        var provider = new FakeProvider(_ => PostalLookupResult.Unavailable);
        var geo = Service(provider);

        Assert.Null(await geo.LookupPostalAsync("US", "10002", Ct));
        Assert.Null(await geo.LookupPostalAsync("US", "10002", Ct));
        Assert.Equal(2, provider.Asked.Count);
    }

    [Theory]
    [InlineData("USA", "94526")]
    [InlineData("US", "9")]
    [InlineData("US", "94526/../x")]
    public async Task Du_lieu_nhap_sai_khong_hoi_nguon(string country, string postal)
    {
        var provider = new FakeProvider(_ => throw new InvalidOperationException("không được gọi"));

        Assert.Null(await Service(provider).LookupPostalAsync(country, postal, Ct));
        Assert.Empty(provider.Asked);
    }

    [Fact]
    public async Task Danh_sach_nuoc_loi_thi_tra_rong_khong_nem_loi() =>
        Assert.Empty(await Service(new FakeProvider(_ => PostalLookupResult.NotFound)).GetCountriesAsync(Ct));
}

public class GeoapifyParserTests
{
    [Fact]
    public void Doc_goi_y_dia_chi_dien_dia_chi_thanh_pho_tinh_ma_buu_chinh()
    {
        // Rút gọn đúng định dạng Geoapify autocomplete (format=json)
        const string json = """
            { "results": [
              { "country_code": "us", "housenumber": "123", "street": "Main Street", "city": "Austin", "state": "Texas", "state_code": "TX",
                "postcode": "78701", "address_line1": "123 Main Street", "formatted": "123 Main Street, Austin, TX 78701, United States of America",
                "result_type": "building" },
              { "country_code": "de", "housenumber": "5", "street": "Hauptstraße", "city": "Berlin", "state": "Berlin", "postcode": "10115",
                "address_line1": "Café Mitte", "formatted": "Café Mitte, Hauptstraße 5, 10115 Berlin, Germany", "result_type": "amenity" },
              { "country_code": "us", "city": "Austin", "state": "Texas", "state_code": "TX", "postcode": "78701",
                "address_line1": "Austin", "formatted": "Austin, TX, United States of America", "result_type": "city" },
              { "country_code": "ca", "city": "Toronto", "formatted": "Toronto, ON, Canada", "result_type": "city" },
              { "country_code": "us", "street": "Main Street", "city": "Austin", "address_line1": "Main Street",
                "result_type": "street" }
            ] }
            """;

        var us = GeoapifyParser.Suggestions(JsonDocument.Parse(json), "US");

        Assert.Equal(2, us.Count); // bỏ kết quả nước khác và kết quả thiếu formatted
        Assert.Equal(new AddressSuggestion("123 Main Street, Austin, TX 78701, United States of America", "123 Main Street", "Austin", "Texas", "TX", "78701", "US"), us[0]);
        Assert.Equal("", us[1].Address1); // gợi ý cấp thành phố không điền ô địa chỉ

        var de = GeoapifyParser.Suggestions(JsonDocument.Parse(json), "de").Single();
        Assert.Equal("Hauptstraße 5", de.Address1); // địa điểm có tên → ghép đường + số nhà theo thứ tự của nước đó
    }

    [Fact]
    public void Dia_chi_Nhat_giu_so_khoi_nha_khi_khong_co_so_nha()
    {
        // Geoapify trả địa chỉ Nhật dạng amenity: address_line1 = số khối, không có housenumber.
        const string json = """
            { "results": [ { "country_code": "jp", "street": "Atago Hitoikizaka", "address_line1": "2-1-1", "city": "Tama", "state": "Tokyo",
                             "postcode": "206-0014", "formatted": "2-1-1, Atago Hitoikizaka, Tama, TK 206-0014, Japan", "result_type": "amenity" } ] }
            """;

        var jp = GeoapifyParser.Suggestions(JsonDocument.Parse(json), "JP").Single();

        Assert.Equal(("2-1-1, Atago Hitoikizaka", "Tama", "Tokyo", "206-0014"), (jp.Address1, jp.City, jp.State, jp.PostalCode));
    }

    [Fact]
    public void Goi_y_cap_khu_vuc_dien_ten_khu_vuc_vao_dia_chi_1()
    {
        // UAE: Geoapify trả khu vực (suburb) — tên khu vực chính là phần địa chỉ khách cần.
        const string json = """
            { "results": [
              { "country_code": "ae", "suburb": "Ras Al Khor Industrial 3", "city": "Dubai", "state": "Dubai Emirate",
                "address_line1": "Ras Al Khor Industrial 3", "formatted": "Ras Al Khor Industrial 3, Dubai, Dubai Emirate, United Arab Emirates",
                "result_type": "suburb" },
              { "country_code": "ae", "city": "Dubai", "state": "Dubai Emirate", "address_line1": "Dubai",
                "formatted": "Dubai, Dubai Emirate, United Arab Emirates", "result_type": "district" }
            ] }
            """;

        var ae = GeoapifyParser.Suggestions(JsonDocument.Parse(json), "AE");

        Assert.Equal(("Ras Al Khor Industrial 3", "Dubai", "Dubai Emirate"), (ae[0].Address1, ae[0].City, ae[0].State));
        Assert.Equal("", ae[1].Address1); // tên khu vực trùng thành phố thì không điền lại
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "results": {} }""")]
    [InlineData("[]")]
    public void Du_lieu_la_thi_tra_rong(string json) => Assert.Empty(GeoapifyParser.Suggestions(JsonDocument.Parse(json), "US"));
}

/// <summary>Tên GeoNames chữ không Latin → Latin; tên Latin giữ nguyên (18/11/2026).</summary>
public class LatinNamesTests
{
    [Theory]
    [InlineData("RU", "Москва", "Moskva")]
    [InlineData("RU", "Екатеринбург", "Ekaterinburg")]
    [InlineData("RU", "Ростов-На-Дону", "Rostov-Na-Donu")]
    [InlineData("UA", "Київ", "Kyiv")]
    [InlineData("UA", "Харків", "Kharkiv")]
    [InlineData("UA", "Запоріжжя", "Zaporizhzhia")]
    [InlineData("BY", "Малое Бабино", "Maloe Babino")]
    [InlineData("BG", "София / Sofija", "Sofija")]
    [InlineData("BG", "Пловдив", "Plovdiv")]
    [InlineData("KR", "서울", "Seoul")]
    [InlineData("KR", "부산", "Busan")]
    [InlineData("KR", "평택", "Pyeongtaek")]
    [InlineData("KR", "경기", "Gyeonggi")]
    [InlineData("KR", "고덕면", "Godeokmyeon")]
    [InlineData("DE", "München", "München")]
    [InlineData("CZ", "Nové Město", "Nové Město")]
    public void Doi_sang_chu_Latin_ten_Latin_giu_nguyen(string cc, string text, string expected) =>
        Assert.Equal(expected, LatinNames.ToLatin(cc, text));

    [Theory]
    [InlineData("서울특별시", "중구", "서울")]
    [InlineData("부산광역시", "해운대구", "부산")]
    [InlineData("경기도", "평택시", "평택")]
    [InlineData("경기도", "수원시 장안구", "수원")]
    [InlineData("경기도", "가평군", null)]
    public void Han_Quoc_chon_cap_thanh_pho(string admin1, string admin2, string? expected) =>
        Assert.Equal(expected, LatinNames.KoreanCity(admin1, admin2));

    [Fact]
    public void Trung_Quoc_thanh_pho_lay_adminName2_bo_duoi_quan_huyen_thanh_khu_vuc()
    {
        using var doc = JsonDocument.Parse("""
            { "postalcodes": [
              { "placeName": "Changping District", "adminName1": "Beijing", "adminCode1": "22", "adminName2": "Beijing", "adminName3": "Changping" },
              { "placeName": "Fogang County", "adminName1": "Guangdong", "adminCode1": "30", "adminName2": "Qingyuan Shi", "adminName3": "Fogang Xian" },
              { "placeName": "Minhe Hui and Tu Autonomous County", "adminName1": "Qinghai", "adminCode1": "06", "adminName2": "Haidong Diqu" },
              { "placeName": "Tianjin Urban", "adminName1": "Tianjin", "adminCode1": "28", "adminName2": "Tianjin Municipality" },
              { "placeName": "Chengdu", "adminName1": "Sichuan", "adminCode1": "32", "adminName2": "Chengdu Shi" },
              { "placeName": "Shenzhen", "adminName1": "Guangdong", "adminCode1": "30" }
            ] }
            """);
        var places = GeoNamesParser.Postal(doc, "CN", "X")!.Places;
        Assert.Equal(
        [
            new PostalPlace("Beijing", "Beijing", "22", "Changping District"),
            new PostalPlace("Qingyuan", "Guangdong", "30", "Fogang County"),
            new PostalPlace("Haidong", "Qinghai", "06", "Minhe Hui and Tu Autonomous County"),
            new PostalPlace("Tianjin", "Tianjin", "28", null),
            new PostalPlace("Chengdu", "Sichuan", "32", null),
            new PostalPlace("Shenzhen", "Guangdong", "30", null)
        ], places);
    }

    [Fact]
    public void Singapore_thanh_pho_la_Singapore_ten_duong_thanh_khu_vuc()
    {
        using var sg = JsonDocument.Parse("""{ "postalcodes": [ { "placeName": "Bayfront Avenue", "countryCode": "SG", "postalcode": "018956" } ] }""");
        var info = GeoNamesParser.Postal(sg, "SG", "018956")!;
        Assert.Equal("Singapore", info.City);
        Assert.Equal(new PostalPlace("Singapore", null, null, "Bayfront Avenue"), info.Places.Single());
    }

    [Fact]
    public void Doc_GeoNames_Han_Quoc_va_Nga_ra_chu_Latin()
    {
        using var kr = JsonDocument.Parse("""
            { "postalcodes": [ { "placeName": "고덕면", "adminName1": "경기도", "adminCode1": "41", "adminName2": "평택시", "adminName3": "고덕면" },
                               { "placeName": "평택시", "adminName1": "경기도", "adminCode1": "41", "adminName2": "평택시" } ] }
            """);
        var info = GeoNamesParser.Postal(kr, "KR", "17789")!;
        Assert.Equal([new PostalPlace("Pyeongtaek", "Gyeonggi", "41", "Godeokmyeon"), new PostalPlace("Pyeongtaek", "Gyeonggi", "41", null)], info.Places);

        using var seoul = JsonDocument.Parse("""
            { "postalcodes": [ { "placeName": "중구", "adminName1": "서울특별시", "adminCode1": "11", "adminName2": "중구" } ] }
            """);
        Assert.Equal(new PostalPlace("Seoul", "Seoul", "11", "Junggu"), GeoNamesParser.Postal(seoul, "KR", "04524")!.Places.Single());

        using var ru = JsonDocument.Parse("""{ "postalcodes": [ { "placeName": "Москва", "adminName1": "Москва" } ] }""");
        Assert.Equal(("Moskva", "Moskva"), (GeoNamesParser.Postal(ru, "RU", "101000")!.City, GeoNamesParser.Postal(ru, "RU", "101000")!.State));
    }
}

/// <summary>Dòng thành phố Geoapify thêm vào gợi ý mã bưu chính (18/11/2026).</summary>
public class PostalExtraRulesTests
{
    [Theory]
    [InlineData("ID", "City of Medan", "Medan")]
    [InlineData("ID", "Bandung City", "Bandung")]
    [InlineData("ID", "Central Jakarta", "Central Jakarta")]
    [InlineData("ID", "Kota Bandung", "Bandung")]
    [InlineData("ID", "Jakarta Timur", "Jakarta Timur")]
    [InlineData("PH", "Cebu City", "Cebu City")]
    [InlineData("CO", "Perímetro Urbano Barranquilla", "Barranquilla")]
    [InlineData("EE", "Pärnu linn", "Pärnu")]
    [InlineData("UA", "Odesa Urban Hromada", "Odesa")]
    [InlineData("PK", "Bhimber Tehsil", "Bhimber")]
    [InlineData("JP", "Osaka", "Osaka")]
    public void Cat_chu_thua_ten_thanh_pho(string cc, string name, string expected) => Assert.Equal(expected, PostalExtraRules.CityName(cc, name));

    [Theory]
    [InlineData("ID", "id")] // 13630 → "Jakarta Timur" như DHL, không phải "East Jakarta"
    [InlineData("id", "id")]
    [InlineData("US", "en")]
    [InlineData("CN", "en")]
    public void Indonesia_hoi_Geoapify_tieng_Indonesia(string cc, string lang) =>
        Assert.Equal(lang, VietAnExpress.Shipments.Geo.Geoapify.GeoapifyPostalCityProvider.Lang(cc));

    [Theory]
    [InlineData("PH", "Tugbok District")]
    [InlineData("TH", "Nong Hoi Subdistrict Municipality")]
    [InlineData("KR", "서남동")]
    [InlineData("BD", "Dhaka Division")]
    [InlineData("ID", null)]
    public void Ten_khong_dung_duoc_thi_khong_them(string cc, string? name) => Assert.Null(PostalExtraRules.CityName(cc, name));

    [Fact]
    public void Trung_Quoc_quan_cua_thanh_pho_truc_thuoc_thi_them_ten_thanh_pho()
    {
        Assert.Equal(new PostalSuggestion("200040", "Shanghai", "Shanghai", null, null),
            PostalExtraRules.Extra("CN", "200040", new PostalCity("Jing'an District", "Shanghai", null, "200040"), []));
        Assert.Null(PostalExtraRules.Extra("CN", "510630", new PostalCity("Tianhe District", "Guangdong", null, "510630"), []));
        Assert.Equal("Shanghai", PostalExtraRules.Extra("CN", "201203", new PostalCity("Pudong", "Shanghai", null, "201203"), [])?.City);
    }

    [Fact]
    public void Trung_voi_dong_GeoNames_cung_ma_thi_khong_them()
    {
        IReadOnlyList<PostalSuggestion> same = [new PostalSuggestion("530-0001", "Osaka", "Osaka Fu", "32", null)];
        Assert.Null(PostalExtraRules.Extra("JP", "530-0001", new PostalCity("Osaka", null, null, "530-0001"), same));
    }

    [Fact]
    public void Tinh_Geoapify_khong_Latin_hoac_trong_thi_lay_tinh_GeoNames()
    {
        IReadOnlyList<PostalSuggestion> same = [new PostalSuggestion("530-0001", "Umeda", "Osaka Fu", "32", null)];
        Assert.Equal(new PostalSuggestion("530-0001", "Osaka", "Osaka Fu", "32", null),
            PostalExtraRules.Extra("JP", "530-0001", new PostalCity("Osaka", null, null, "5300001"), same));
    }

    [Fact]
    public void Doc_thanh_pho_Geoapify_theo_ma()
    {
        using var doc = JsonDocument.Parse("""
            {"results":[{"country_code":"id","postcode":"40111","city":"Bandung City","state":"West Java","suburb":"Braga"},
                        {"country_code":"my","postcode":"40111","city":"Shah Alam"},{"country_code":"id","city":"Bandung"}]}
            """);
        Assert.Equal([new PostalCity("Bandung City", "West Java", null, "40111")], VietAnExpress.Shipments.Geo.Geoapify.GeoapifyParser.PostalCities(doc, "ID"));
        using var none = JsonDocument.Parse("""{"results":[]}""");
        Assert.Empty(VietAnExpress.Shipments.Geo.Geoapify.GeoapifyParser.PostalCities(none, "ID"));
    }
}
