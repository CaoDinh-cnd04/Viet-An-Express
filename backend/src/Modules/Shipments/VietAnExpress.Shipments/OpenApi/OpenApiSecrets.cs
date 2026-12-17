using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Sinh secret cho khách và mã hóa / giải mã bằng AES-256-GCM với khóa chủ <see cref="OpenApiOptions.SecretKey"/>.
/// Không băm được vì máy chủ cần secret gốc để kiểm HMAC. Dạng lưu: nonce (12) + tag (16) + bản mã.
/// </summary>
internal sealed class OpenApiSecrets(IOptions<OpenApiOptions> options)
{
    private const int NonceSize = 12, TagSize = 16;
    private readonly byte[]? _key = ParseKey(options.Value.SecretKey);

    /// <summary>Chưa cấu hình khóa chủ = Open API tắt (mọi request bị từ chối).</summary>
    public bool Enabled => _key is not null;

    /// <summary>Secret mới: 32 byte ngẫu nhiên, base64url (43 ký tự).</summary>
    public static string NewSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public byte[] Encrypt(string secret)
    {
        var key = _key ?? throw new InvalidOperationException("Chưa cấu hình OpenApi:SecretKey");
        var plain = Encoding.UTF8.GetBytes(secret);
        var output = new byte[NonceSize + TagSize + plain.Length];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize));
        return output;
    }

    public string Decrypt(byte[] cipher)
    {
        var key = _key ?? throw new InvalidOperationException("Chưa cấu hình OpenApi:SecretKey");
        var plain = new byte[cipher.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(cipher.AsSpan(0, NonceSize), cipher.AsSpan(NonceSize + TagSize), cipher.AsSpan(NonceSize, TagSize), plain);
        return Encoding.UTF8.GetString(plain);
    }

    /// <summary>Mã xác thực HMAC-SHA256 cho token link nhãn — khóa tách từ khóa chủ (không dùng thẳng khóa mã hóa secret).</summary>
    public byte[] Mac(ReadOnlySpan<byte> data)
    {
        var key = _key ?? throw new InvalidOperationException("Chưa cấu hình OpenApi:SecretKey");
        var labelKey = HMACSHA256.HashData(key, "openapi-label-token"u8);
        return HMACSHA256.HashData(labelKey, data);
    }

    private static byte[]? ParseKey(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        var key = Convert.FromBase64String(base64.Trim());
        return key.Length == 32 ? key : throw new InvalidOperationException("OpenApi:SecretKey phải là 32 byte (base64)");
    }
}
