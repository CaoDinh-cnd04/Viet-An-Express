using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Customers.NewCustomers;

/// <summary>
/// Sổ khách mới đã được quản trị / CS gán người phụ trách (16/11/2026). Cần vì "chưa gán" đọc theo Staff_ID = Reg_ID (người tạo):
/// gán lại đúng người đã tạo khách (vd sale son.hieu tạo, CS gán son.hieu) thì Staff_ID vẫn bằng Reg_ID, trước đây hiện nhầm "Chưa gán".
/// Không thêm cột / bảng (người dùng chốt): bộ nhớ + file <c>App_Data/new-customer-assigned.json</c> (danh sách CustomerID).
/// Mất file chỉ làm khách tự-gán-cho-người-tạo hiện lại "Chưa gán" — phụ trách thật (Staff_ID) không đổi.
/// </summary>
internal sealed class NewCustomerAssignments
{
    private readonly ConcurrentDictionary<long, byte> _assigned = new();
    private readonly Lock _fileLock = new();
    private readonly string? _file;
    private readonly ILogger<NewCustomerAssignments>? _logger;

    public NewCustomerAssignments(IHostEnvironment env, ILogger<NewCustomerAssignments> logger)
    {
        _file = Path.Combine(env.ContentRootPath, "App_Data", "new-customer-assigned.json");
        _logger = logger;
        Load();
    }

    /// <summary>Chỉ bộ nhớ — test.</summary>
    internal NewCustomerAssignments() { }

    public bool IsAssigned(long customerId) => _assigned.ContainsKey(customerId);

    public void MarkAssigned(long customerId)
    {
        if (_assigned.TryAdd(customerId, 0)) Save();
    }

    /// <summary>Dòng khách mới trống được dùng lại cho khách khác → phải gán lại từ đầu.</summary>
    public void Forget(long customerId)
    {
        if (_assigned.TryRemove(customerId, out _)) Save();
    }

    private void Load()
    {
        try
        {
            if (_file is null || !File.Exists(_file)) return;
            foreach (var id in JsonSerializer.Deserialize<long[]>(File.ReadAllText(_file)) ?? []) _assigned[id] = 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger?.LogWarning(ex, "Không đọc được sổ khách mới đã gán {File}", _file);
        }
    }

    private void Save()
    {
        if (_file is null) return;
        lock (_fileLock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                var temp = _file + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_assigned.Keys.Order().ToArray()));
                File.Move(temp, _file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger?.LogWarning(ex, "Không ghi được sổ khách mới đã gán {File} — chỉ còn trong bộ nhớ tới khi khởi động lại", _file);
            }
        }
    }
}
