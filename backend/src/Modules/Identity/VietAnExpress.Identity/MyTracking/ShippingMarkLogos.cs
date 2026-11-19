using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.Identity.Shared;

namespace VietAnExpress.Identity.MyTracking;

/// <summary>
/// Logo riêng của khách trên shipping mark: TCustomer.Logo_ShippingMark → TCommonFile, như proc in bill hệ thống cũ.
/// Trả về data URL để in nhúng sẵn ảnh (nút copy ảnh của trang in chỉ chụp được ảnh đã nhúng).
/// Ảnh tìm ở thư mục Upload rồi tới site cũ; không lấy được thì bỏ qua, trang in dùng logo Việt An.
/// </summary>
internal sealed partial class ShippingMarkLogos(
    IdentityDbContext db, MyTrackingImageStore images, HttpClient http, IMemoryCache cache, IConfiguration configuration, ILogger<ShippingMarkLogos> logger)
    : IShippingMarkLogos
{
    internal const int MaxBytes = 300 * 1024;
    private const string Folder = "Logo_ShippingMark";
    private static readonly TimeSpan Found = TimeSpan.FromHours(6);
    private static readonly TimeSpan Missing = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyDictionary<long, string>> GetDataUrisAsync(IReadOnlyCollection<long> customerIds, CancellationToken cancellationToken = default)
    {
        var files = new Dictionary<long, string>();
        foreach (var chunk in customerIds.Where(id => id > 0).Distinct().Chunk(1000))
        {
            var rows = await db.MyTrackingBrands.AsNoTracking()
                .Where(b => chunk.Contains(b.CustomerId) && b.LogoFileId != null)
                .Join(db.CommonFiles.AsNoTracking(), b => b.LogoFileId!.Value, f => f.Id, (b, f) => new { b.CustomerId, f.ServerFileName })
                .ToListAsync(cancellationToken);
            foreach (var r in rows)
                if (IsSafeFileName(r.ServerFileName)) files[r.CustomerId] = r.ServerFileName.Trim();
        }

        var loaded = await Task.WhenAll(files.Values.Distinct().Select(async name => (Name: name, Uri: await LoadAsync(name, cancellationToken))));
        var uris = loaded.Where(x => x.Uri.Length > 0).ToDictionary(x => x.Name, x => x.Uri);
        return files.Where(f => uris.ContainsKey(f.Value)).ToDictionary(f => f.Key, f => uris[f.Value]);
    }

    /// <summary>Tên tệp trong TCommonFile chỉ gồm ký tự an toàn — không để dữ liệu cũ ghép thành đường dẫn khác. Hàm thuần — có test.</summary>
    internal static bool IsSafeFileName(string? name) => name is not null && SafeName().IsMatch(name.Trim());

    /// <summary>Ảnh hợp lệ → data URL theo chữ ký tệp; quá lớn / không phải ảnh → null. Hàm thuần — có test.</summary>
    internal static string? ToDataUri(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaxBytes) return null;
        var span = bytes.AsSpan();
        string? type = span.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "image/png"
            : span.StartsWith(new byte[] { 0xff, 0xd8, 0xff }) ? "image/jpeg"
            : span.StartsWith("GIF8"u8) ? "image/gif"
            : bytes.Length >= 12 && span[..4].SequenceEqual("RIFF"u8) && span.Slice(8, 4).SequenceEqual("WEBP"u8) ? "image/webp"
            : null;
        return type is null ? null : $"data:{type};base64,{Convert.ToBase64String(bytes)}";
    }

    private async Task<string> LoadAsync(string name, CancellationToken ct)
    {
        var key = $"shipping-mark-logo:{name}";
        if (cache.TryGetValue(key, out string? cached) && cached is not null) return cached;
        var uri = await ReadLocalAsync(name, ct) ?? await DownloadAsync(name, ct) ?? "";
        cache.Set(key, uri, uri.Length > 0 ? Found : Missing);
        return uri;
    }

    private async Task<string?> ReadLocalAsync(string name, CancellationToken ct)
    {
        if (images.Find(Folder, name) is not { } file || new FileInfo(file.Path).Length > MaxBytes) return null;
        return ToDataUri(await File.ReadAllBytesAsync(file.Path, ct));
    }

    private async Task<string?> DownloadAsync(string name, CancellationToken ct)
    {
        var bases = new[] { configuration["MyTracking:LegacyAssetBaseUrl"] ?? "https://mytracking.top", "https://vietanexpress.com.vn" }
            .Select(b => b.TrimEnd('/')).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var site in bases)
        {
            try
            {
                using var response = await http.GetAsync($"{site}/Upload/{Folder}/{name}", HttpCompletionOption.ResponseHeadersRead, ct);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > MaxBytes) continue;
                if (ToDataUri(await response.Content.ReadAsByteArrayAsync(ct)) is { } uri) return uri;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning("Không tải được logo shipping mark {File} từ {Site}: {Message}", name, site, e.Message);
            }
        }
        return null;
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)*\.(png|jpe?g|webp|gif)$", RegexOptions.IgnoreCase)]
    private static partial Regex SafeName();
}
