using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.Pod;

/// <summary>POD 1 bill: giờ giao (giờ địa phương ghi trên POD), người ký nhận, nơi giao; CS tải lên (USERS.ID + tên đăng nhập), lúc tải (giờ Việt Nam).</summary>
internal sealed record PodEntry(string Bill, DateTime DeliveredAt, string Receiver, string? Location, int ByUserId, string? ByName, DateTime UploadedAt);

internal interface IPodLog
{
    PodEntry? Get(string bill);
    string? FilePath(string bill);
    void Save(PodEntry entry, byte[] pdf);
    void Update(PodEntry entry);
    void Remove(string bill);
}

/// <summary>
/// POD CS tải lên (09/12/2026) — không bảng / cột DB mới, không ghi Order_Tracking của hệ thống cũ (tác vụ tracking cũ không ghi đè được):
/// thông tin ở <c>App_Data/pod/pods.json</c>, file ở <c>App_Data/pod/{bill}.pdf</c> (ngoài thư mục web, chỉ tải qua API cho CS).
/// </summary>
internal sealed partial class PodLog : IPodLog
{
    private readonly ConcurrentDictionary<string, PodEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _fileLock = new();
    private readonly string _folder;
    private readonly string _file;
    private readonly ILogger<PodLog> _logger;

    public PodLog(IHostEnvironment env, ILogger<PodLog> logger)
    {
        _folder = Path.Combine(env.ContentRootPath, "App_Data", "pod");
        _file = Path.Combine(_folder, "pods.json");
        _logger = logger;
        Load();
    }

    /// <summary>Số bill dùng làm khóa / tên file: bỏ khoảng trắng; chỉ chữ, số, "-" (không cho đường dẫn).</summary>
    public static string? Key(string? bill)
    {
        var key = (bill ?? "").Replace(" ", "", StringComparison.Ordinal).Trim();
        return key.Length is > 0 and <= 50 && SafeBill().IsMatch(key) ? key.ToUpperInvariant() : null;
    }

    public PodEntry? Get(string bill) => Key(bill) is { } key ? _entries.GetValueOrDefault(key) : null;

    public string? FilePath(string bill) =>
        Key(bill) is { } key && File.Exists(Path.Combine(_folder, key + ".pdf")) ? Path.Combine(_folder, key + ".pdf") : null;

    public void Save(PodEntry entry, byte[] pdf)
    {
        var key = Key(entry.Bill) ?? throw new ArgumentException("Số bill không hợp lệ", nameof(entry));
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(Path.Combine(_folder, key + ".pdf"), pdf);
        Update(entry with { Bill = key });
    }

    public void Update(PodEntry entry)
    {
        var key = Key(entry.Bill) ?? throw new ArgumentException("Số bill không hợp lệ", nameof(entry));
        _entries[key] = entry with { Bill = key };
        Persist();
    }

    public void Remove(string bill)
    {
        if (Key(bill) is not { } key || !_entries.TryRemove(key, out _)) return;
        Persist();
        try { File.Delete(Path.Combine(_folder, key + ".pdf")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogWarning(ex, "Không xóa được file POD {Bill}", key); }
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_file)) return;
            foreach (var (key, entry) in JsonSerializer.Deserialize<Dictionary<string, PodEntry>>(File.ReadAllText(_file)) ?? [])
                _entries[key] = entry;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.LogWarning(ex, "Không đọc được sổ POD {File}", _file);
        }
    }

    private void Persist()
    {
        lock (_fileLock)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                var temp = _file + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_entries));
                File.Move(temp, _file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Không ghi được sổ POD {File} — chỉ còn trong bộ nhớ tới khi khởi động lại", _file);
            }
        }
    }

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex SafeBill();
}
