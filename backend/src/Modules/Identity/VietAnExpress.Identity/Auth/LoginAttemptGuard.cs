using System.Collections.Concurrent;
using VietAnExpress.Identity.Staff;

namespace VietAnExpress.Identity.Auth;

/// <summary>
/// Khóa tạm theo tên đăng nhập khi nhập sai mật khẩu nhiều lần — bổ sung cho giới hạn theo IP (đổi IP liên tục vẫn bị chặn).
/// Giữ trong bộ nhớ, không dùng bảng DB: khởi động lại ứng dụng thì đếm lại từ đầu.
/// Sai <see cref="MaxFailures"/> lần trong <see cref="Window"/> → khóa; hết khóa mà sai tiếp đủ <see cref="MaxFailures"/> lần thì khóa lâu gấp đôi
/// (19/11/2026, trước khóa cố định 15 phút): 5 → 10 → 20 → 40 phút… tối đa <see cref="MaxLockout"/> (<see cref="LockoutFor"/>).
/// Đăng nhập đúng hoặc <see cref="StrikeReset"/> không nhập sai thì xóa bộ đếm, lần khóa sau lại bắt đầu từ 5 phút.
/// </summary>
internal sealed class LoginAttemptGuard(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    /// <summary>Lần khóa đầu.</summary>
    public static readonly TimeSpan Lockout = TimeSpan.FromMinutes(5);
    /// <summary>Trần thời gian khóa — người khác cố tình nhập sai cũng không chặn khách quá 1 ngày.</summary>
    public static readonly TimeSpan MaxLockout = TimeSpan.FromHours(24);
    /// <summary>Không nhập sai lần nào trong khoảng này thì quên các lần đã khóa.</summary>
    public static readonly TimeSpan StrikeReset = TimeSpan.FromHours(24);
    /// <summary>Chặn bộ nhớ phình khi bị dò hàng loạt tên đăng nhập; vượt thì dọn mục đã hết hạn.</summary>
    private const int MaxEntries = 20_000;

    /// <param name="Strikes">Số lần đã bị khóa liên tiếp (lần khóa kế tiếp = <see cref="LockoutFor"/>(Strikes)).</param>
    private sealed record Entry(int Failures, DateTimeOffset WindowStart, DateTimeOffset? LockedUntil, int Strikes, DateTimeOffset LastFailure);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>Thời gian khóa của lần khóa thứ <paramref name="strike"/> + 1: 5 phút × 2^strike, tối đa <see cref="MaxLockout"/>. Hàm thuần — có test.</summary>
    public static TimeSpan LockoutFor(int strike)
    {
        var minutes = Lockout.TotalMinutes * Math.Pow(2, Math.Clamp(strike, 0, 30));
        return minutes >= MaxLockout.TotalMinutes ? MaxLockout : TimeSpan.FromMinutes(minutes);
    }

    /// <summary>Thời gian còn bị khóa; null = được thử đăng nhập.</summary>
    public TimeSpan? LockedFor(string userName)
    {
        var now = clock.GetUtcNow();
        return _entries.TryGetValue(Key(userName), out var e) && e.LockedUntil > now ? e.LockedUntil - now : null;
    }

    public void Failed(string userName)
    {
        var now = clock.GetUtcNow();
        if (_entries.Count > MaxEntries) Prune(now);
        _entries.AddOrUpdate(Key(userName),
            _ => new Entry(1, now, null, 0, now),
            (_, e) =>
            {
                if (e.LockedUntil > now) return e;
                var strikes = now - e.LastFailure > StrikeReset ? 0 : e.Strikes;
                // Hết cửa sổ 15 phút hoặc vừa hết khóa → đếm lại số lần sai, giữ số lần đã khóa.
                var fresh = now - e.WindowStart > Window || e.LockedUntil is not null;
                var failures = (fresh ? 0 : e.Failures) + 1;
                var start = fresh ? now : e.WindowStart;
                return failures >= MaxFailures
                    ? new Entry(failures, start, now + LockoutFor(strikes), strikes + 1, now)
                    : new Entry(failures, start, null, strikes, now);
            });
    }

    public void Succeeded(string userName) => _entries.TryRemove(Key(userName), out _);

    private void Prune(DateTimeOffset now)
    {
        foreach (var (key, e) in _entries)
            if (!(e.LockedUntil > now) && now - e.LastFailure > StrikeReset) _entries.TryRemove(key, out _);
    }

    private static string Key(string userName) => userName.Trim().ToLowerInvariant();
}
