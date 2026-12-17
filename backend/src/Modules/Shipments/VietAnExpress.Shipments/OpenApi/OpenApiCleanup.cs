using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Dọn vietan_openapi mỗi 6 giờ: đơn khóa thử quá 30 ngày (OPEN_API.md mục 3), nhật ký request quá 180 ngày (OPEN_API_DATABASE.md).
/// Xóa từng lô 5000 dòng để không khóa bảng lâu. Database chưa có / lỗi → ghi log, lần sau thử lại.
/// </summary>
internal sealed class OpenApiCleanup(IServiceScopeFactory scopes, OpenApiSecrets secrets, TimeProvider clock, ILogger<OpenApiCleanup> logger)
    : BackgroundService
{
    public static readonly TimeSpan SandboxKeep = TimeSpan.FromDays(30), LogKeep = TimeSpan.FromDays(180);
    private const int Batch = 5000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!secrets.Enabled) return; // Open API chưa bật trên máy này
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<OpenApiDbContext>();
                var now = clock.GetUtcNow().UtcDateTime;
                var sandbox = await DeleteAsync(db.SandboxShipments.Where(s => s.CreatedAt < now - SandboxKeep).OrderBy(s => s.Id), stoppingToken);
                var logs = await DeleteAsync(db.RequestLogs.Where(l => l.At < now - LogKeep).OrderBy(l => l.Id), stoppingToken);
                if (sandbox + logs > 0) logger.LogInformation("Open API dọn {Sandbox} đơn thử, {Logs} dòng nhật ký", sandbox, logs);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Open API dọn dữ liệu lỗi — thử lại sau");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private static async Task<int> DeleteAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
    {
        var total = 0;
        int deleted;
        do
        {
            deleted = await query.Take(Batch).ExecuteDeleteAsync(ct);
            total += deleted;
        }
        while (deleted == Batch);
        return total;
    }
}
