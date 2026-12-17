using System.Data;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Phần dùng chung của tạo / xem đơn Open API: khóa theo reference, số bill của đơn, dựng response.</summary>
internal static class OpenApiShipmentStore
{
    public static string StatusText(byte status) => status switch
    {
        ApiShipment.Draft => "DRAFT",
        ApiShipment.Issued => "ISSUED",
        ApiShipment.Cancelled => "CANCELLED",
        _ => "PROCESSING"
    };

    /// <summary>
    /// Giữ khóa sp_getapplock (theo phiên) tới khi Dispose: 2 request cùng reference xử lý lần lượt (5.4). Khóa theo phiên vì đơn thật
    /// ghi qua nhiều lần lưu ở 2 database — không gói được trong 1 transaction.
    /// </summary>
    public static async Task<IAsyncDisposable> LockAsync(OpenApiDbContext db, OpenApiKey key, string reference, CancellationToken ct)
    {
        var resource = $"openapi:{key.ClientId}:{(key.IsTest ? "t" : "l")}:{reference.Trim().ToUpperInvariant()}";
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 30000; SELECT @r;";
            var p = cmd.CreateParameter();
            p.ParameterName = "@res";
            p.DbType = DbType.String;
            p.Value = resource;
            cmd.Parameters.Add(p);
            if (Convert.ToInt32(await cmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture) < 0)
                throw new TimeoutException($"Không giữ được khóa {resource}");
        }
        catch
        {
            await db.Database.CloseConnectionAsync();
            throw;
        }
        return new Release(db, resource);
    }

    private sealed class Release(OpenApiDbContext db, string resource) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var cmd = db.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = "EXEC sp_releaseapplock @Resource = @res, @LockOwner = 'Session';";
                var p = cmd.CreateParameter();
                p.ParameterName = "@res";
                p.DbType = DbType.String;
                p.Value = resource;
                cmd.Parameters.Add(p);
                await cmd.ExecuteNonQueryAsync();
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }

    /// <summary>
    /// Vận đơn đã cấp của đơn API: dòng MaVanDon gốc + (hub mỗi kiện 1 bill) các dòng tách ra lúc in — cùng khách, cùng Ref no., ID sau dòng gốc.
    /// Đọc lại từ database (không lấy theo kết quả in) để có số bill cuối cùng sau khi cấp lại số trùng hệ thống cũ.
    /// </summary>
    public static async Task<List<(string Bill, int Id)>> IssuedBillsAsync(ShipmentsDbContext db, int customerId, int maVanDonId, string reference,
        int expected, CancellationToken ct)
    {
        var rows = await db.LegacyOrders.IgnoreQueryFilters()
            .Where(o => o.CustomerId == customerId && o.OrderNumber != null && o.Id >= maVanDonId
                && (o.Id == maVanDonId || o.CustomerBill == reference))
            .OrderBy(o => o.Id).Take(Math.Max(1, expected))
            .Select(o => new { o.Id, o.OrderNumber })
            .ToListAsync(ct);
        if (rows.Count == 0 || rows[0].Id != maVanDonId) return [];
        return [.. rows.Select(o => (o.OrderNumber!.Value.ToString(CultureInfo.InvariantCulture), checked((int)o.Id)))];
    }

    public static OpenApiOutcome FromError(Error error) => error.Type switch
    {
        ErrorType.Validation or ErrorType.BusinessRule => OpenApiOutcome.Fail(OpenApiResult.ValidationError, error.Message,
            new OpenApiFieldError("", error.Code, error.Message)),
        ErrorType.NotFound => OpenApiOutcome.Fail(OpenApiResult.NotFound, error.Message),
        _ => OpenApiOutcome.Fail(OpenApiResult.InternalError, error.Message)
    };

    public static byte[] Compress(OpenApiShipmentRequest body)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal))
            JsonSerializer.Serialize(gzip, body, OpenApiJson.Options);
        return output.ToArray();
    }

    public static OpenApiShipmentRequest? Decompress(byte[] payload)
    {
        using var gzip = new GZipStream(new MemoryStream(payload), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<OpenApiShipmentRequest>(gzip, OpenApiJson.Options);
    }

    /// <summary>Số bill trả khách của đơn khóa thử: hub mỗi kiện 1 bill thì "T0000012-1", "T0000012-2"…</summary>
    public static IReadOnlyList<string> SandboxBills(ApiSandboxShipment s, bool perPackage) =>
        s.Status == ApiShipment.Draft ? []
        : perPackage && s.Pieces > 1 ? [.. Enumerable.Range(1, s.Pieces).Select(k => $"{s.BillCode}-{k}")]
        : [s.BillCode];

    public static string Iso(DateTime utc) => OpenApiRules.Iso(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)));

    /// <summary>Ngày giờ hệ thống cũ lưu theo giờ Việt Nam (không múi giờ).</summary>
    public static string IsoVn(DateTime vietnam) =>
        new DateTimeOffset(DateTime.SpecifyKind(vietnam, DateTimeKind.Unspecified), TimeSpan.FromHours(7))
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    public const byte CancelPending = 1, CancelRejected = 2, CancelApproved = 3;

    /// <summary>
    /// Cập nhật đơn API theo dữ liệu portal / CS lúc khách xem: nháp CS đã in → ghi số bill; đơn bị xóa (Status 2) hoặc nháp bị xóa hẳn → CANCELLED
    /// (yêu cầu hủy đang chờ thì thành APPROVED); yêu cầu hủy CS đã xử lý mà đơn vẫn còn → REJECTED. Trả yêu cầu hủy (nếu có) để dựng cancelRequest.
    /// </summary>
    public static async Task<OrderCancelRequestInfo?> SyncAsync(OpenApiDbContext odb, ShipmentsDbContext db, IOrderCancelRequests cancels,
        ApiShipment row, LegacyOrder? order, int customerId, DateTime nowUtc, CancellationToken ct)
    {
        var info = row.CancelContactId is { } contactId ? (await cancels.GetAsync([contactId], ct)).GetValueOrDefault(contactId) : null;
        var changed = true;
        if (order is null || order.Status == LegacyOrder.DeletedStatus)
        {
            if (row.Status == ApiShipment.Cancelled) changed = false;
            else
            {
                row.Status = ApiShipment.Cancelled;
                row.CancelledAt = nowUtc;
                if (row.CancelStatus == CancelPending) row.CancelStatus = CancelApproved;
            }
        }
        else if (row.Status == ApiShipment.Draft && order.OrderNumber is not null)
        {
            var expected = PackageBills.Applies(order.ServiceName) ? PackageBills.Max : 1;
            var bills = await IssuedBillsAsync(db, customerId, row.MaVanDonId!.Value, row.Reference, expected, ct);
            row.Bills = [.. bills.Select((b, i) => new ApiShipmentBill { PackageNo = (short)(i + 1), BillCode = b.Bill, MaVanDonId = b.Id })];
            row.Status = ApiShipment.Issued;
            row.IssuedAt = nowUtc;
        }
        else if (row.CancelStatus == CancelPending && info?.Done == true) row.CancelStatus = CancelRejected;
        else changed = false;
        if (changed) await odb.SaveChangesAsync(ct);
        return info;
    }

    /// <summary>cancelRequest của GET đơn (6.7); chưa từng gửi yêu cầu hủy → null.</summary>
    public static object? CancelRequest(byte? status, OrderCancelRequestInfo? info, string? requestNo = null, DateTime? requestedAtVn = null, string? note = null) =>
        status is null ? null : new
        {
            status = status switch { CancelPending => "PENDING", CancelRejected => "REJECTED", _ => "APPROVED" },
            requestNo = info?.RequestNo ?? requestNo,
            requestedAt = (info?.CreatedAt ?? requestedAtVn) is { } at ? IsoVn(at) : null,
            note = status == CancelRejected ? info?.LastCsReply ?? note : null
        };

    /// <summary>Trạng thái vận chuyển (8.5) của đơn thật theo MaVanDon.</summary>
    public static string TrackingStatus(ApiShipment row, LegacyOrder order) => row switch
    {
        { Status: ApiShipment.Draft } => "DRAFT",
        { Status: ApiShipment.Cancelled } => "CANCELLED",
        { CancelStatus: CancelPending } => "CANCEL_REQUESTED",
        _ when !string.IsNullOrWhiteSpace(order.Pod) => "DELIVERED",
        _ when order.SentDate is not null => "IN_TRANSIT",
        _ => "CREATED"
    };

    public static readonly string[] SandboxTracking = ["", "CREATED", "RECEIVED", "IN_TRANSIT", "DELIVERED", "CANCEL_REQUESTED", "CANCELLED"];
}
