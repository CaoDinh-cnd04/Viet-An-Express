using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Không đơn nào đi HUB-EZ — dùng cho test không liên quan tracking HUB-EZ.</summary>
internal sealed class NoHubEz : IHubEzTracking
{
    public static readonly NoHubEz Instance = new();
    public string? CodeFor(OrderTrack? legacy, string? serviceName, string? billConnect) => null;
    public Task<IReadOnlyDictionary<string, HubEzTrack>> TrackAsync(IReadOnlyCollection<string> hawbNumbers, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, HubEzTrack>>(new Dictionary<string, HubEzTrack>());
}

public class HubEzHubsTests
{
    [Theory]
    [InlineData("Chuyên tuyến|EU", "Chuyên tuyến - EU; Chuyên tuyến - UK", true)]
    [InlineData("Chuyên tuyến|UK", "Chuyên tuyến - EU;Chuyên tuyến - UK", true)]
    [InlineData("Chuyên tuyến|USA - Sea", "Chuyên tuyến - USA - Sea", true)]
    [InlineData("chuyên tuyến|eu", "Chuyên tuyến - EU", true)]
    [InlineData("Chuyên tuyến|Thailand - AIR", "Chuyên tuyến - *", true)]
    [InlineData("DHL|Singapore", "Chuyên tuyến - *", false)]
    [InlineData("Chuyên tuyến|USA", "Chuyên tuyến - USA - Sea", false)]
    [InlineData("Chuyên tuyến|EU", "", false)]
    [InlineData(null, "Chuyên tuyến - EU", false)]
    public void Hub_cau_hinh_khop_cot_Dich_Vu(string? service, string rules, bool expected) =>
        Assert.Equal(expected, HubEzHubs.Matches(service, rules));
}

public class HubEzParserTests
{
    private const string Tracking = """
        { "result": [
            { "searchHawbForTrackList": [
                { "desc": "Order Created", "eventTime": "2019-01-07 14:57:10", "statusCode": "C", "locationName": "Hong Kong" },
                { "desc": "Out for Delivery", "eventTime": "2019-01-10 05:40:58", "statusCode": "IT", "locationName": "Australia" },
                { "desc": "Transfer to DEST", "eventTime": "2019-01-09 12:21:57", "statusCode": "IT", "locationName": "Australia" }
              ],
              "hawbNumber": "816004025647", "result": true, "resultMsg": "", "signed": true },
            { "searchHawbForTrackList": [], "hawbNumber": "error_number", "result": false, "resultMsg": "There is no information on this HAWB in the system", "signed": false }
          ],
          "targetUrl": null, "success": true, "error": null, "unAuthorizedRequest": false, "__abp": true }
        """;

    [Fact]
    public void Doc_hanh_trinh_moi_nhat_truoc_va_bo_ma_khong_co()
    {
        using var doc = JsonDocument.Parse(Tracking);
        var track = Assert.Single(HubEzParser.Tracks(doc));
        Assert.Equal("816004025647", track.HawbNumber);
        Assert.True(track.Signed);
        Assert.Equal(["Out for Delivery", "Transfer to DEST", "Order Created"], track.Events.Select(e => e.Description));
        Assert.Equal(new DateTime(2019, 1, 10, 5, 40, 58), track.Events[0].Time);
        Assert.Equal("Australia", track.Events[0].Location);
    }

    [Fact]
    public void Doc_token_va_nhan_biet_token_het_han()
    {
        using var ok = JsonDocument.Parse("""{ "result": "abc.def", "success": true, "error": null, "unAuthorizedRequest": false }""");
        using var fail = JsonDocument.Parse("""{ "result": null, "success": false, "error": { "message": "Invalid user name or password" }, "unAuthorizedRequest": false }""");
        using var expired = JsonDocument.Parse("""{ "result": null, "success": false, "unAuthorizedRequest": true }""");
        Assert.Equal("abc.def", HubEzParser.Token(ok));
        Assert.Null(HubEzParser.Token(fail));
        Assert.True(HubEzParser.IsUnauthorized(expired));
        Assert.False(HubEzParser.IsUnauthorized(ok));
    }

    [Fact]
    public void JSON_la_khong_lam_hong() =>
        Assert.Empty(HubEzParser.Tracks(JsonDocument.Parse("""{ "result": "x" }""")));
}

public class HubEzEventsTests
{
    private static readonly HubEzTrack Track = new("H1",
        [new HubEzEvent(new DateTime(2026, 10, 20, 9, 5, 0), "Arrived at destination", "Germany", "IT")], Signed: false);

    [Fact]
    public void Hanh_trinh_HUB_EZ_nam_giua_POD_va_cac_moc_cu()
    {
        IReadOnlyList<OrderEventDto> legacy =
        [
            new("21/10/2026 10:00", "Đã giao hàng", null),
            new("18/10/2026", "Hàng đã rời kho Việt An Express", null),
            new("17/10/2026", "Đã tạo vận đơn", null)
        ];
        var merged = HubEzEvents.Merge(legacy, Track, hasPod: true);
        Assert.Equal(["Đã giao hàng", "Arrived at destination", "Hàng đã rời kho Việt An Express", "Đã tạo vận đơn"], merged.Select(e => e.Title));
        Assert.Equal("20/10/2026 09:05", merged[1].Time);
        Assert.Equal("Germany", merged[1].Location);
    }

    [Fact]
    public void Da_co_POD_trong_database_thi_bo_dong_da_giao_trung_cua_hang()
    {
        var track = new HubEzTrack("H1",
        [
            new HubEzEvent(new DateTime(2026, 1, 13, 13, 48, 0), "Delivered", "Mexico", "DL"),
            new HubEzEvent(new DateTime(2026, 1, 13, 9, 6, 0), "On FedEx vehicle for delivery", "Mexico", "OD"),
            new HubEzEvent(new DateTime(2026, 1, 13, 8, 0, 0), "With delivering courier", "Mexico", "WC")
        ], Signed: true);
        IReadOnlyList<OrderEventDto> legacy = [new("13/01/2026 13:48", "Đã giao hàng", null), new("05/01/2026", "Đã tạo vận đơn", null)];
        Assert.Equal(["Đã giao hàng", "On FedEx vehicle for delivery", "With delivering courier", "Đã tạo vận đơn"],
            HubEzEvents.Merge(legacy, track, hasPod: true).Select(e => e.Title));
        // Chưa có POD trong database → giữ dòng Delivered của hãng.
        Assert.Equal("Delivered", HubEzEvents.Merge([new("05/01/2026", "Đã tạo vận đơn", null)], track, hasPod: false)[0].Title);
    }

    [Theory]
    [InlineData("Delivered", true)]
    [InlineData("DELIVERED Signed for by: W.WILLIAN", true)]
    [InlineData("Delivery", true)]
    [InlineData("Not delivered", false)]
    [InlineData("Undelivered - address", false)]
    [InlineData("With delivering courier", false)]
    [InlineData("Out for delivery", false)]
    [InlineData("Delivery attempted", false)]
    public void Nhan_dung_su_kien_da_giao_cua_hang(string description, bool delivered) =>
        Assert.Equal(delivered, HubEzEvents.IsDeliveredEvent(description));

    [Fact]
    public void Database_co_hanh_trinh_van_goi_HUB_EZ_de_ghep_chang_LINEX()
    {
        var withTracking = new OrderTrack("6191381", new DateTime(2026, 11, 13), new HubEzTrack("6191381", [new HubEzEvent(null, "Picked up", null, null)], false),
            null, false, ConnectAwb: "7063250983", SupplierId: 30);
        Assert.Equal("7063250983", HubEzHubs.Code(withTracking, new HashSet<int> { 30 }, "DHL|Singapore", "7063250983", ""));
        Assert.Equal("7063250983", HubEzHubs.Code(withTracking with { Track = null }, new HashSet<int> { 30 }, "DHL|Singapore", "7063250983", ""));
    }

    [Fact]
    public void Chua_giao_thi_HUB_EZ_len_dau_khong_co_HUB_EZ_thi_giu_nguyen()
    {
        IReadOnlyList<OrderEventDto> legacy = [new("17/10/2026", "Đã tạo vận đơn", null)];
        Assert.Equal(["Arrived at destination", "Đã tạo vận đơn"], HubEzEvents.Merge(legacy, Track, hasPod: false).Select(e => e.Title));
        Assert.Same(legacy, HubEzEvents.Merge(legacy, null, hasPod: false));
    }
}

public class HubEzTrackingClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private const string TrackBody = """
        { "result": [ { "searchHawbForTrackList": [ { "desc": "Order Created", "eventTime": "2026-10-20 08:00:00", "statusCode": "C", "locationName": "VN" } ],
          "hawbNumber": "H1", "result": true, "signed": false } ], "success": true, "unAuthorizedRequest": false }
        """;

    private static HubEzTrackingClient Client(FakeHandler handler, string user = "test", string hubs = "Chuyên tuyến - EU") =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://test.hub-ez.com/") },
            Options.Create(new HubEzOptions { UserName = user, Password = "123456", Hubs = hubs, SupplierIds = "30,113,1145,1154" }),
            new MemoryCache(new MemoryCacheOptions()), NullLogger<HubEzTrackingClient>.Instance);

    [Fact]
    public async Task Dang_nhap_roi_lay_hanh_trinh_va_luu_dem()
    {
        var paths = new List<string>();
        var handler = new FakeHandler(req =>
        {
            paths.Add(req.RequestUri!.AbsolutePath);
            return req.RequestUri.AbsolutePath.EndsWith("Authenticate", StringComparison.Ordinal)
                ? FakeHandler.Json("""{ "result": "tok", "success": true, "unAuthorizedRequest": false }""")
                : FakeHandler.Json(TrackBody);
        });
        var client = Client(handler);

        var first = await client.TrackAsync(["H1"], Ct);
        var second = await client.TrackAsync(["h1"], Ct);

        Assert.Equal("Order Created", Assert.Single(first["H1"].Events).Description);
        Assert.True(second.ContainsKey("h1"));
        Assert.Equal(["/api/account/Authenticate", "/api/services/app/hawb/ApiGetHawbTracking"], paths); // lần 2 lấy từ bộ đệm
    }

    [Fact]
    public async Task Token_het_han_thi_dang_nhap_lai_mot_lan()
    {
        var logins = 0;
        var tracks = 0;
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("Authenticate", StringComparison.Ordinal))
                return FakeHandler.Json($$"""{ "result": "tok{{++logins}}", "success": true }""");
            tracks++;
            return req.Headers.Authorization?.Parameter == "tok1"
                ? FakeHandler.Json("""{ "result": null, "success": false, "unAuthorizedRequest": true }""", HttpStatusCode.Unauthorized)
                : FakeHandler.Json(TrackBody);
        });

        var result = await Client(handler).TrackAsync(["H1"], Ct);

        Assert.True(result.ContainsKey("H1"));
        Assert.Equal(2, logins);
        Assert.Equal(2, tracks);
    }

    [Fact]
    public async Task HUB_EZ_loi_thi_tra_rong_khong_nem_loi()
    {
        var result = await Client(new FakeHandler(_ => throw new HttpRequestException("mất mạng"))).TrackAsync(["H1"], Ct);
        Assert.Empty(result);
    }

    [Fact]
    public async Task Moi_ma_goi_rieng_ma_loi_khong_keo_ma_khac_loi_nhanh_thu_lai_1_lan_qua_gio_thi_thoi()
    {
        var calls = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("Authenticate", StringComparison.Ordinal))
                return FakeHandler.Json("""{ "result": "tok", "success": true }""");
            var hawb = System.Text.Json.JsonSerializer.Deserialize<string[]>(req.Content!.ReadAsStringAsync().Result)!.Single();
            var n = calls.AddOrUpdate(hawb, 1, (_, c) => c + 1);
            if (hawb == "BAD") throw new HttpRequestException("mất mạng");
            if (hawb == "FLAKY" && n == 1) throw new HttpRequestException("chập chờn lần đầu");
            if (hawb == "SLOW") throw new TaskCanceledException("quá giờ");
            return FakeHandler.Json(TrackBody.Replace("\"H1\"", $"\"{hawb}\"", StringComparison.Ordinal));
        });

        var result = await Client(handler).TrackAsync(["H1", "BAD", "FLAKY", "SLOW"], Ct);

        Assert.Equal(["FLAKY", "H1"], result.Keys.Order());
        Assert.Equal(2, calls["BAD"]);   // lỗi nhanh → thử lại đúng 1 lần
        Assert.Equal(2, calls["FLAKY"]); // lần 2 được
        Assert.Equal(1, calls["SLOW"]);  // quá giờ → không thử lại (18/11/2026: HUB-EZ chậm 10–19 giây/mã)
        Assert.Equal(1, calls["H1"]);
    }

    [Fact]
    public async Task HUB_EZ_tra_loi_khong_co_ma_thi_nho_khong_hoi_lai_ngay()
    {
        var tracks = 0;
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.AbsolutePath.EndsWith("Authenticate", StringComparison.Ordinal))
                return FakeHandler.Json("""{ "result": "tok", "success": true }""");
            Interlocked.Increment(ref tracks);
            return FakeHandler.Json("""{ "result": [], "success": true }""");
        });
        var client = Client(handler);

        Assert.Empty(await client.TrackAsync(["NEW1"], Ct));
        Assert.Empty(await client.TrackAsync(["NEW1"], Ct));
        Assert.Equal(1, tracks);
    }

    [Fact]
    public async Task Chua_cau_hinh_tai_khoan_thi_khong_goi_HUB_EZ()
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("không được gọi"));
        var client = Client(handler, user: "");
        Assert.Null(client.CodeFor(Linex(30, "H1"), "Chuyên tuyến|EU", "H1"));
        Assert.Empty(await client.TrackAsync(["H1"], Ct));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void Chi_don_thuoc_hub_cau_hinh_va_co_ma_hang()
    {
        var client = Client(new FakeHandler(_ => throw new InvalidOperationException()));
        Assert.Equal("H1", client.CodeFor(null, "Chuyên tuyến|EU", " H1 "));
        Assert.Null(client.CodeFor(null, "Chuyên tuyến|EU", " "));
        Assert.Null(client.CodeFor(null, "DHL|Singapore", "H1"));
    }

    private static OrderTrack Linex(int? supplierId, string? connectAwb) =>
        new("6191381", new DateTime(2026, 11, 13), null, null, false, ConnectAwb: connectAwb, SupplierId: supplierId);

    [Fact]
    public void Don_dai_ly_LINEX_tra_HUB_EZ_theo_ConnectAWB_khong_can_cau_hinh_hub()
    {
        // 13/11/2026 đối chiếu dữ liệu thật: LINEX SIN / DXB / AU (SupplierID 30 / 113 / 1154) đều tra ra trên HUB-EZ theo Orders.ConnectAWB.
        var client = Client(new FakeHandler(_ => throw new InvalidOperationException()), hubs: "");
        Assert.Equal("7063250983", client.CodeFor(Linex(30, "7063250983"), "DHL|Singapore", "7063250983"));
        Assert.Equal("816201543986", client.CodeFor(Linex(1154, "816201543986"), "Chuyên tuyến|AU_Toll Vip (Hàng thường)", null));
        // ConnectAWB trống → Bill_Connect của MaVanDon.
        Assert.Equal("22001749974", client.CodeFor(Linex(113, null), "Chuyên tuyến|Dubai", "22001749974"));
        // Đại lý khác (vd CLE 8), hoặc chưa khai thác (không có dòng Orders) và không thuộc hub cấu hình → không tra HUB-EZ.
        Assert.Null(client.CodeFor(Linex(8, "123"), "DHL|Singapore", "123"));
        Assert.Null(client.CodeFor(null, "DHL|Singapore", "123"));
        Assert.Equal([30, 113, 1154], HubEzHubs.SupplierIds(" 30; 113,x ,1154").Order());
    }
}
