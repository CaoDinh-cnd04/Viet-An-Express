using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Tracking;
using Xunit;

namespace VietAnExpress.Shipments.Tests.Application;

/// <summary>Không có dbo.Orders / dbo.Order_Tracking — dùng cho test không liên quan hành trình hệ thống cũ.</summary>
internal sealed class NoOrderTracking : IOrderTracking
{
    public static readonly NoOrderTracking Instance = new();
    public Task<IReadOnlyDictionary<string, OrderTrack>> FindAsync(IReadOnlyCollection<string> orderNumbers, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, OrderTrack>>(new Dictionary<string, OrderTrack>());
}

/// <summary>Hành trình hệ thống cũ (dbo.Orders + dbo.Order_Tracking) như trang tracking cũ hiện.</summary>
public class OrderTrackingTests
{
    private static readonly DateTime Today = new(2026, 10, 30);

    [Fact]
    public void Tach_su_kien_tu_JSON_cua_hang_ngay_gio_rieng_va_dia_diem_long_nhau()
    {
        const string json = """
            {"meta":{"code":200},"data":{"tracking_number":"1234","origin_info":{"trackinfo":[
              {"date":"2026-10-22","time":"11:35","description":"Clearance delay","location":{"city":"GUANGXI","country":"CHINA"}},
              {"date":"2026-10-21","time":"19:42","description":"Departed Facility in Ha Noi","location":"Ha Noi - VN"},
              {"date":"2026-10-22","time":"05:51","description":"Arrived at Sort Facility Wuxu","location":"GUANGXI, CHINA"}
            ]}}}
            """;
        var events = OrderTrackingData.Parse(json);
        Assert.Equal(["Clearance delay", "Arrived at Sort Facility Wuxu", "Departed Facility in Ha Noi"], events.Select(e => e.Description));
        Assert.Equal(new DateTime(2026, 10, 22, 11, 35, 0), events[0].Time);
        Assert.Equal("GUANGXI, CHINA", events[0].Location);
    }

    [Theory]
    [InlineData("""[{"Checkpoint_Time":"2026-10-20T21:11:00+07:00","Message":"Departed Facility in Ho Chi Minh","Location":"Ho Chi Minh - VN"}]""", "Departed Facility in Ho Chi Minh")]
    [InlineData("""{"shipments":[{"events":[{"timestamp":"2026-10-20T21:11:00","status":{"description":"Shipment picked up"},"location":{"address":{"addressLocality":"HO CHI MINH"}}}]}]}""", "Shipment picked up")]
    public void Nhieu_dang_JSON_hang_khac_nhau(string json, string description)
    {
        var e = Assert.Single(OrderTrackingData.Parse(json));
        Assert.Equal((description, new DateTime(2026, 10, 20, 21, 11, 0)), (e.Description, e.Time));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("""[{"time":"11:35","description":"Chỉ có giờ, không có ngày"}]""")]
    public void Du_lieu_khong_doc_duoc_thi_khong_co_su_kien(string? json) => Assert.Empty(OrderTrackingData.Parse(json));

    [Fact]
    public void Khong_tach_duoc_JSON_thi_dung_su_kien_cuoi_LastEvent()
    {
        var track = OrderTrackingData.ToTrack("6178081", new OrderTrackingRow
        {
            TrackingData = "{}", StatusString = "transit",
            LastEventDate = new DateTime(2026, 10, 22, 11, 35, 0), LastEventContent = " Clearance delay ", LastEventLocation = "GUANGXI, CHINA"
        });
        var e = Assert.Single(track.Events);
        Assert.Equal(("Clearance delay", "GUANGXI, CHINA"), (e.Description, e.Location));
        Assert.False(track.Signed);
        Assert.True(OrderTrackingData.IsDelivered("delivered"));
        Assert.False(OrderTrackingData.IsDelivered("undelivered"));
        Assert.False(OrderTrackingData.IsDelivered("out for delivery"));
    }

    [Fact]
    public void Don_da_khai_thac_co_ngay_gui_va_hanh_trinh_cua_Order_Tracking()
    {
        // Như bill 6178081: MaVanDon chưa có ngày gửi; Orders.OrderDate = 20/10, Order_Tracking có hành trình hãng.
        var row = new LegacyOrder { OrderNumber = 6178081, CreateDate = new DateTime(2026, 10, 19), ConsigneeCity = "KUNSHAN", ConsigneeCountry = "China" };
        var track = new HubEzTrack("6178081", [new HubEzEvent(new DateTime(2026, 10, 22, 11, 35, 0), "Clearance delay", "GUANGXI, CHINA", null)], false);
        var legacy = new OrderTrack("6178081", new DateTime(2026, 10, 20), track, null, false);

        var r = LegacyTrackingMapper.ToResult("6178081", row, Today, legacy: legacy);

        Assert.Equal(("fly", "20/10/2026"), (r.Status, r.ShipDate));
        Assert.Equal(["Clearance delay", "Đã tạo vận đơn"], r.Events!.Select(e => e.Title));
        Assert.Equal("22/10/2026 11:35", r.Events![0].Time);
        Assert.Equal("ok", LegacyTrackingMapper.ToResult("6178081", row, Today, legacy: legacy with { Delivered = true }).Status);
    }

    [Fact]
    public void Hanh_trinh_chuyen_tuyen_Order_Tracking_NoiDong_ngay_cong_SortOrder_gio_cot_Time()
    {
        // Như trang cũ bill 6178081: gửi 20/10, mẫu Carriers_NoiDong SortOrder 0 / 1 / 2.
        var events = OrderTrackingData.Domestic(
        [
            new DomesticEventRow { OrderNumber = "6178081", EventDate = new DateTime(2026, 10, 20), Time = "21:11", Status = "Departed Facility in Ho Chi Minh", Location = "Ho Chi Minh - VN" },
            new DomesticEventRow { OrderNumber = "6178081", EventDate = new DateTime(2026, 10, 22), Time = "11:35", Status = "Clearance delay", Location = "GUANGXI, CHINA" },
            new DomesticEventRow { OrderNumber = "6178081", EventDate = new DateTime(2026, 10, 21), Time = "19:42", Status = " Departed Facility in Ha Noi ", Location = "Ha Noi - VN" },
            new DomesticEventRow { OrderNumber = "6178081", EventDate = new DateTime(2026, 10, 21), Time = null, Status = "" }
        ]);
        Assert.Equal(["Clearance delay", "Departed Facility in Ha Noi", "Departed Facility in Ho Chi Minh"], events.Select(e => e.Description));
        Assert.Equal((new DateTime(2026, 10, 22, 11, 35, 0), "GUANGXI, CHINA"), (events[0].Time, events[0].Location));
    }

    [Fact]
    public void Buoc_mau_hom_nay_chua_toi_gio_thi_chua_hien_nhu_trang_cu()
    {
        // 18/11/2026 10:18: bill 6193183 trang cũ dừng ở 08:59, portal hiện cả "Customs update 19:28".
        var rows = new[]
        {
            new DomesticEventRow { OrderNumber = "6193183", EventDate = new DateTime(2026, 11, 18), Time = "08:59", Status = "Processed In warehouse" },
            new DomesticEventRow { OrderNumber = "6193183", EventDate = new DateTime(2026, 11, 18), Time = "19:28", Status = "Customs update" },
            new DomesticEventRow { OrderNumber = "6193183", EventDate = new DateTime(2026, 11, 17), Time = "21:48", Status = "Arrived at Sort Facility" }
        };
        var events = OrderTrackingData.Domestic(rows, new DateTime(2026, 11, 18, 10, 18, 0));
        Assert.Equal(["Processed In warehouse", "Arrived at Sort Facility"], events.Select(e => e.Description));
        Assert.Equal(3, OrderTrackingData.Domestic(rows).Count);
    }

    [Fact]
    public void Bill_chi_co_o_Orders_van_tra_duoc()
    {
        var legacy = new OrderTrack("6178081", new DateTime(2026, 10, 20), null, null, false, 201008, "KUNSHAN, China", "DHL");
        var r = LegacyTrackingMapper.FromOrder("6178081", legacy);
        Assert.Equal((true, "fly", "KUNSHAN, China", "20/10/2026"), (r.Found, r.Status, r.Destination, r.ShipDate));
        Assert.Empty(r.Events!);
    }

    [Fact]
    public void Order_Tracking_ghep_HUB_EZ_bo_dong_trung()
    {
        // 17/11/2026 (bill 6186489): chặng DHL ở Order_Tracking + chặng LINEX ở HUB-EZ hiện đủ như trang cũ.
        var dhl = new HubEzEvent(Today.AddDays(-12).AddHours(20), "Customs update", "SINGAPORE - SG", null);
        var hub = new HubEzTrack("H1",
        [
            new HubEzEvent(Today.AddDays(-5).AddHours(17), "Clearance Event", "AUCKLAND - NEW ZEALAND", null),
            new HubEzEvent(dhl.Time, " customs UPDATE ", "SINGAPORE", null), // trùng thời điểm + nội dung với database
            new HubEzEvent(dhl.Time!.Value.AddHours(-7), "Customs  update", "SINGAPORE", null) // cùng sự kiện, HUB-EZ ghi giờ khác múi
        ], true);
        var legacy = new OrderTrack("1", Today, new HubEzTrack("1", [dhl], false), null, false);

        var merged = LegacyTrackingMapper.Carrier(hub, legacy)!;

        Assert.Equal(["Clearance Event", "Customs update"], merged.Events.Select(e => e.Description));
        Assert.Equal("SINGAPORE - SG", merged.Events[1].Location); // trùng thì giữ dòng database
        Assert.True(merged.Signed);

        var empty = new HubEzTrack("H1", [], false);
        var noTracking = new OrderTrack("2", Today, null, null, false);
        Assert.Same(legacy.Track, LegacyTrackingMapper.Carrier(empty, legacy));
        Assert.Same(hub, LegacyTrackingMapper.Carrier(hub, noTracking));
        Assert.Same(empty, LegacyTrackingMapper.Carrier(empty, null));
    }

    /// <summary>TrackingData thật của bill 6178018 (máy chủ, 13/11/2026): 14 sự kiện FedEx.</summary>
    private const string Fedex6178018 = """
        [{"datetime":"2026-10-23 11:15:00","location":"CHARLOTTE, NC","status":"Delivered"},{"datetime":"2026-10-23 07:29:05","location":"PINEVILLE, NC","status":"On FedEx vehicle for delivery"},{"datetime":"2026-10-23 07:25:15","location":"PINEVILLE, NC","status":"At local FedEx facility"},{"datetime":"2026-10-23 03:51:00","location":"MEMPHIS, TN","status":"Departed FedEx hub"},{"datetime":"2026-10-23 02:36:00","location":"SENNAN-SHI","status":"On the way"},{"datetime":"2026-10-23 02:15:00","location":"MEMPHIS, TN","status":"International shipment release - Import"},{"datetime":"2026-10-23 00:25:00","location":"MEMPHIS, TN","status":"Arrived at FedEx hub"},{"datetime":"2026-10-22 12:43:00","location":"SINGAPORE","status":"On the way"},{"datetime":"2026-10-21 22:13:00","location":"SINGAPORE","status":"At local FedEx facility"},{"datetime":"2026-10-21 17:09:00","location":"SINGAPORE","status":"On the way"},{"datetime":"2026-10-20 21:42:00","location":"SINGAPORE","status":"At local FedEx facility"},{"datetime":"2026-10-20 19:15:00","location":"SINGAPORE","status":"Left FedEx origin facility"},{"datetime":"2026-10-20 18:13:00","location":"SINGAPORE","status":"Picked up (Package received after FedEx cutoff)"},{"datetime":"2026-10-19 03:01:32","location":null,"status":"Shipment information sent to FedEx"}]
        """;

    [Fact]
    public void Gop_hanh_trinh_noi_dia_va_hanh_trinh_hang_nhu_trang_cu()
    {
        // 13/11/2026: bill 6178018 trang cũ hiện cả mốc HCM / Singapore (Order_Tracking_NoiDong) lẫn FedEx (TrackingData);
        // portal trước chỉ hiện mốc nội địa, mất 13 sự kiện FedEx.
        var carrier = OrderTrackingData.ToTrack("6178018", new OrderTrackingRow { TrackingData = Fedex6178018, StatusString = "Delivered" });
        Assert.Equal(14, carrier.Events.Count);
        var domestic = OrderTrackingData.Domestic(
        [
            new DomesticEventRow { OrderNumber = "6178018", EventDate = new DateTime(2026, 10, 20), Time = "20:06", Status = "Customs update", Location = "SINGAPORE - SG" },
            new DomesticEventRow { OrderNumber = "6178018", EventDate = new DateTime(2026, 10, 20), Time = "15:14", Status = "Shipment has departed", Location = "HO CHI MINH - VN" },
            new DomesticEventRow { OrderNumber = "6178018", EventDate = new DateTime(2026, 10, 19), Time = "15:41", Status = "Shipment Pickup", Location = "HO CHI MINH - VN" }
        ]);
        var track = OrderTrackingData.Combine("6178018", domestic, carrier)!;
        Assert.Equal(17, track.Events.Count);
        Assert.True(track.Signed);
        Assert.Equal("Delivered", track.Events[0].Description);
        // Xếp theo thời gian: 20/10 21:42 FedEx → 20:06 nội địa → 19:15 / 18:13 FedEx → 15:14 nội địa.
        Assert.Equal(["At local FedEx facility", "Customs update", "Left FedEx origin facility", "Picked up (Package received after FedEx cutoff)", "Shipment has departed"],
            track.Events.Where(e => e.Time?.Date == new DateTime(2026, 10, 20)).Select(e => e.Description));
        // Không có nội địa → giữ nguyên hành trình hãng; trùng y hệt chỉ giữ 1.
        Assert.Same(carrier, OrderTrackingData.Combine("6178018", [], carrier));
        Assert.Equal(14, OrderTrackingData.Combine("6178018", [carrier.Events[0]], carrier)!.Events.Count);
    }
}
