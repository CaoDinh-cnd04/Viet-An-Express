using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OpenApi;

namespace VietAnExpress.Shipments.DeveloperPortal;

/// <summary>Trang Tổng quan: số đơn hôm nay / 30 ngày, request + lỗi 24 giờ của môi trường đang xem; các bước "Bắt đầu nhanh" tính trên Sandbox.</summary>
internal sealed record GetDevOverviewQuery(int ClientId, bool IsTest) : IRequest<DevOverviewDto>;

internal sealed class GetDevOverviewHandler(OpenApiDbContext db, TimeProvider clock) : IRequestHandler<GetDevOverviewQuery, DevOverviewDto>
{
    public async Task<DevOverviewDto> Handle(GetDevOverviewQuery q, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        // Hôm nay theo giờ Việt Nam, đổi lại UTC để so cột CreatedAt (UTC).
        var todayUtc = new DateTimeOffset(VietnamTime.ToVietnam(now).Date, TimeSpan.FromHours(7)).UtcDateTime;
        var since30 = now.UtcDateTime.AddDays(-30);
        var since24h = now.UtcDateTime.AddHours(-24);

        int today, days30;
        if (q.IsTest)
        {
            var rows = db.SandboxShipments.Where(s => s.ClientId == q.ClientId);
            today = await rows.CountAsync(s => s.CreatedAt >= todayUtc, ct);
            days30 = await rows.CountAsync(s => s.CreatedAt >= since30, ct);
        }
        else
        {
            var rows = db.Shipments.Where(s => s.ClientId == q.ClientId && s.Status != ApiShipment.Pending);
            today = await rows.CountAsync(s => s.CreatedAt >= todayUtc, ct);
            days30 = await rows.CountAsync(s => s.CreatedAt >= since30, ct);
        }
        var logs = db.RequestLogs.Where(l => l.ClientId == q.ClientId && l.IsTest == q.IsTest && l.At >= since24h && l.EndpointId < OpenApiEndpoints.DevLogin);
        var requests = await logs.CountAsync(ct);
        var errors = await logs.CountAsync(l => l.HttpStatus >= 400, ct);

        var keys = await db.Credentials.Where(k => k.ClientId == q.ClientId && k.Status == ApiCredential.Active).Select(k => k.IsTest).ToListAsync(ct);
        var sandbox = db.SandboxShipments.Where(s => s.ClientId == q.ClientId);
        var steps = new DevStepsDto(
            keys.Contains(true),
            await db.RequestLogs.AnyAsync(l => l.ClientId == q.ClientId && l.IsTest && l.HttpStatus < 400 && l.EndpointId < OpenApiEndpoints.DevLogin, ct),
            await sandbox.AnyAsync(ct),
            await sandbox.AnyAsync(s => s.TrackingStatus > 1 || s.Events != null, ct),
            keys.Contains(false));
        return new DevOverviewDto(today, days30, requests, errors, steps);
    }
}
