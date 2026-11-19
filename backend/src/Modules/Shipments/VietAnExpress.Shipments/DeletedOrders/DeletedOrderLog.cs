using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>1 lần xóa đơn: lý do, nhân viên Việt An xóa (USERS.ID + tên đăng nhập), lúc xóa (giờ Việt Nam).</summary>
internal sealed record DeletedOrderEntry(string Reason, int ByUserId, string? ByName, DateTime At);

/// <summary>Nhật ký lý do xóa đơn (MaVanDon.ID → lần xóa gần nhất).</summary>
internal interface IDeletedOrderLog
{
    DeletedOrderEntry? Get(long orderId);
    void Record(long orderId, DeletedOrderEntry entry);
    void Remove(long orderId);
}

/// <summary>
/// Không dùng bảng / cột DB mới (người dùng chốt 12/11/2026: đánh dấu xóa bằng MaVanDon.Status = 2): lý do và giờ xóa giữ trong bộ nhớ +
/// file <c>App_Data/deleted-orders.json</c> như sổ email OTP. Người / ngày xóa còn ở MaVanDon.ModifyUser / ModifyDate, nên mất file chỉ mất
/// lý do và giờ — đơn vẫn ở trạng thái đã xóa.
/// </summary>
internal sealed class DeletedOrderLog : IDeletedOrderLog
{
    private readonly ConcurrentDictionary<long, DeletedOrderEntry> _entries = new();
    private readonly Lock _fileLock = new();
    private readonly string _file;
    private readonly ILogger<DeletedOrderLog> _logger;

    public DeletedOrderLog(IHostEnvironment env, ILogger<DeletedOrderLog> logger)
    {
        _file = Path.Combine(env.ContentRootPath, "App_Data", "deleted-orders.json");
        _logger = logger;
        Load();
    }

    public DeletedOrderEntry? Get(long orderId) => _entries.GetValueOrDefault(orderId);

    public void Record(long orderId, DeletedOrderEntry entry)
    {
        _entries[orderId] = entry;
        Save();
    }

    public void Remove(long orderId)
    {
        if (_entries.TryRemove(orderId, out _)) Save();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_file)) return;
            foreach (var (id, entry) in JsonSerializer.Deserialize<Dictionary<long, DeletedOrderEntry>>(File.ReadAllText(_file)) ?? [])
                _entries[id] = entry;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning(ex, "Không đọc được nhật ký xóa đơn {File}", _file);
        }
    }

    private void Save()
    {
        lock (_fileLock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                var temp = _file + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_entries));
                File.Move(temp, _file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Không ghi được nhật ký xóa đơn {File} — chỉ còn trong bộ nhớ tới khi khởi động lại", _file);
            }
        }
    }
}
