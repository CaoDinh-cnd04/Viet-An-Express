using System.Net;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Tra DHL trực tiếp khi Order_Tracking của bill DHL trống / cũ (18/11/2026).</summary>
public class DhlRulesTests
{
    private static readonly DateTime Now = new(2026, 11, 18, 10, 0, 0);

    internal const string Body = """
        {"shipments":[{"id":"1384397976","service":"express",
          "status":{"timestamp":"2026-11-17T10:21:00+08:00","statusCode":"transit","description":"Arrived at DHL Delivery Facility SINGAPORE - SINGAPORE"},
          "events":[
            {"timestamp":"2026-11-17T10:21:00+08:00","location":{"address":{"addressLocality":"SINGAPORE - SINGAPORE"}},"description":"Arrived at DHL Delivery Facility SINGAPORE - SINGAPORE"},
            {"timestamp":"2026-11-16T22:05:00+07:00","location":{"address":{"addressLocality":"HO CHI MINH CITY - VIETNAM"}},"description":"Departed Facility in HO CHI MINH CITY - VIETNAM"},
            {"timestamp":"2026-11-16T18:40:00+07:00","location":{"address":{"addressLocality":"HO CHI MINH CITY - VIETNAM"}},"description":"Shipment picked up"}
          ]}]}
        """;

    private static readonly HubEzTrack HasEvents =
        new("6190001", [new HubEzEvent(new DateTime(2026, 11, 17, 8, 0, 0), "Shipment picked up", null, null)], false);

    private static OrderTrack Order(string? carrier = "DHL SIN", string? awb = "1384397976", bool delivered = false, DateTime? updated = null,
        HubEzTrack? track = null) =>
        new("6190001", Now.AddDays(-2), track ?? HasEvents, null, delivered, ConnectAwb: awb, CarrierName: carrier, TrackingUpdatedAt: updated);

    [Fact]
    public void Tac_vu_cu_vua_cap_nhat_ma_chua_co_su_kien_thi_van_hoi_DHL()
    {
        // 18/11/2026: 6193153 (DHL SIN) UpdateDate 09:53, LastEvent NULL
        var empty = new HubEzTrack("6193153", [], false);
        Assert.Equal("1384397976", DhlRules.Code(Order(updated: Now.AddMinutes(-10), track: empty), Now, 2));
        Assert.Equal("1384397976", DhlRules.Code(Order(updated: Now.AddMinutes(-10)) with { Track = null }, Now, 2));
    }

    [Fact]
    public void Bill_DHL_chua_tra_hoac_hanh_trinh_cu_thi_hoi_DHL()
    {
        Assert.Equal("1384397976", DhlRules.Code(Order(), Now, 2));
        Assert.Equal("1384397976", DhlRules.Code(Order(updated: Now.AddHours(-3)), Now, 2));
        Assert.Equal("1384397976", DhlRules.Code(Order(awb: " 1384397976 "), Now, 2));
    }

    [Fact]
    public void Khong_hoi_DHL_khi_hanh_trinh_moi_da_giao_khong_phai_DHL_hoac_ma_khong_phai_so()
    {
        Assert.Null(DhlRules.Code(Order(updated: Now.AddMinutes(-30)), Now, 2));
        Assert.Null(DhlRules.Code(Order(delivered: true), Now, 2));
        Assert.Null(DhlRules.Code(Order(carrier: "FEDEX"), Now, 2));
        Assert.Null(DhlRules.Code(Order(carrier: null), Now, 2));
        Assert.Null(DhlRules.Code(Order(awb: "LOCAL SIN"), Now, 2));
        Assert.Null(DhlRules.Code(Order(awb: ""), Now, 2));
    }

    [Fact]
    public void Doc_ket_qua_DHL_moi_nhat_truoc_va_trang_thai_da_giao()
    {
        var track = DhlRules.Parse("1384397976", Body)!;
        Assert.Equal(3, track.Events.Count);
        Assert.Equal("Arrived at DHL Delivery Facility SINGAPORE - SINGAPORE", track.Events[0].Description);
        Assert.Equal("SINGAPORE - SINGAPORE", track.Events[0].Location);
        Assert.Equal(new DateTime(2026, 11, 17, 10, 21, 0), track.Events[0].Time);
        Assert.False(track.Signed);

        var delivered = DhlRules.Parse("1384397976", Body.Replace("\"statusCode\":\"transit\"", "\"statusCode\":\"delivered\"", StringComparison.Ordinal))!;
        Assert.True(delivered.Signed);
        Assert.Null(DhlRules.Parse("X", """{"shipments":[]}"""));
    }

    [Fact]
    public void Ghep_DHL_vao_hanh_trinh_cu_database_thang_DHL_them_su_kien_moi()
    {
        var old = new HubEzTrack("6190001", [new HubEzEvent(new DateTime(2026, 11, 16, 18, 40, 0), "Shipment picked up", "HO CHI MINH CITY - VIETNAM", null)], false);
        var order = Order(updated: Now.AddDays(-1)) with { Track = old };
        var dhl = DhlRules.Parse("1384397976", Body.Replace("\"statusCode\":\"transit\"", "\"statusCode\":\"delivered\"", StringComparison.Ordinal))!;

        var merged = DhlRules.Apply(order, dhl);

        Assert.Equal(3, merged.Track!.Events.Count); // "Shipment picked up" trùng → giữ 1 dòng
        Assert.True(merged.Delivered);
    }
}

[Collection(nameof(DhlQuotaCollection))]
public class DhlTrackingClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DhlTrackingClient Client(FakeHandler handler, string keys = "K1;K2", int limit = 200) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("https://api-eu.dhl.com/") },
            Options.Create(new DhlOptions { ApiKeys = keys, DailyLimit = limit }),
            new MemoryCache(new MemoryCacheOptions()), TimeProvider.System, NullLogger<DhlTrackingClient>.Instance);

    public DhlTrackingClientTests() => DhlTrackingClient.ResetQuota();

    [Fact]
    public async Task Goi_DHL_kem_key_va_luu_dem()
    {
        var handler = new FakeHandler(req =>
        {
            Assert.Equal("/track/shipments", req.RequestUri!.AbsolutePath);
            Assert.Contains("trackingNumber=1384397976", req.RequestUri.Query, StringComparison.Ordinal);
            Assert.True(req.Headers.Contains("DHL-API-Key"));
            return FakeHandler.Json(DhlRulesTests.Body);
        });
        var client = Client(handler);

        Assert.Equal(3, (await client.TrackAsync(["1384397976"], Ct))["1384397976"].Events.Count);
        Assert.Single(await client.TrackAsync(["1384397976"], Ct));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Key_het_luot_thi_chuyen_key_khac()
    {
        var used = new List<string>();
        var handler = new FakeHandler(req =>
        {
            var key = req.Headers.GetValues("DHL-API-Key").Single();
            used.Add(key);
            return key == "K2" ? FakeHandler.Json("{}", HttpStatusCode.TooManyRequests) : FakeHandler.Json(DhlRulesTests.Body);
        });

        var result = await Client(handler).TrackAsync(["1384397976"], Ct);

        Assert.Single(result);
        Assert.Equal(["K2", "K1"], used); // lượt đầu vào K2 (xoay vòng), bị 429 → K1
    }

    [Fact]
    public async Task DHL_khong_co_ma_thi_nho_khong_hoi_lai()
    {
        var handler = new FakeHandler(_ => FakeHandler.Json("""{"title":"No result found"}""", HttpStatusCode.NotFound));
        var client = Client(handler);

        Assert.Empty(await client.TrackAsync(["999"], Ct));
        Assert.Empty(await client.TrackAsync(["999"], Ct));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Het_luot_trong_ngay_thi_khong_goi_nua()
    {
        var handler = new FakeHandler(_ => FakeHandler.Json(DhlRulesTests.Body));
        var client = Client(handler, limit: 1);

        Assert.Single(await client.TrackAsync(["111"], Ct));
        Assert.Empty(await client.TrackAsync(["222"], Ct));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Chua_co_key_thi_tat()
    {
        var handler = new FakeHandler(_ => FakeHandler.Json(DhlRulesTests.Body));
        var client = Client(handler, keys: " ");

        Assert.False(client.Enabled);
        Assert.Empty(await client.TrackAsync(["111"], Ct));
        Assert.Equal(0, handler.Calls);
    }
}

/// <summary>Bộ đếm lượt DHL dùng chung tiến trình → các test client không chạy song song.</summary>
[CollectionDefinition(nameof(DhlQuotaCollection), DisableParallelization = true)]
public class DhlQuotaCollection;
