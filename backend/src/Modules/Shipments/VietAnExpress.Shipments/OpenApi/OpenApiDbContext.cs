using Microsoft.EntityFrameworkCore;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>
/// Database riêng vietan_openapi (backend/docs/OPEN_API_DATABASE.md). Cấu trúc do script
/// backend/scripts/create-vietan-openapi.sql tạo — không dùng migration EF.
/// </summary>
internal sealed class OpenApiDbContext(DbContextOptions<OpenApiDbContext> options) : DbContext(options)
{
    public DbSet<ApiClient> Clients => Set<ApiClient>();
    public DbSet<ApiCredential> Credentials => Set<ApiCredential>();
    public DbSet<ApiClientIp> ClientIps => Set<ApiClientIp>();
    public DbSet<ApiRequestLog> RequestLogs => Set<ApiRequestLog>();
    public DbSet<ApiShipment> Shipments => Set<ApiShipment>();
    public DbSet<ApiShipmentBill> ShipmentBills => Set<ApiShipmentBill>();
    public DbSet<ApiSandboxShipment> SandboxShipments => Set<ApiSandboxShipment>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<ApiClient>(e =>
        {
            e.ToTable("ApiClient", "dbo");
            e.Property(x => x.Account).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.AgreementNo).HasMaxLength(100);
            e.Property(x => x.PortalPasswordHash).HasMaxLength(200).IsUnicode(false);
            e.Property(x => x.RowVer).IsRowVersion();
            e.HasMany(x => x.Credentials).WithOne().HasForeignKey(x => x.ClientId);
            e.HasMany(x => x.Ips).WithOne().HasForeignKey(x => x.ClientId);
        });
        b.Entity<ApiCredential>(e =>
        {
            e.ToTable("ApiCredential", "dbo");
            e.Property(x => x.SecretCipher).HasMaxLength(256);
            e.Property(x => x.SecretLast4).HasMaxLength(4).IsUnicode(false).IsFixedLength();
        });
        b.Entity<ApiClientIp>(e =>
        {
            e.ToTable("ApiClientIp", "dbo");
            e.HasKey(x => new { x.ClientId, x.Cidr });
            e.Property(x => x.Cidr).HasMaxLength(43).IsUnicode(false);
            e.Property(x => x.Note).HasMaxLength(100);
        });
        b.Entity<ApiRequestLog>(e =>
        {
            e.ToTable("ApiRequestLog", "dbo");
            e.Property(x => x.ClientIp).HasMaxLength(16);
            e.Property(x => x.ErrorDetail).HasMaxLength(1000);
        });
        b.Entity<ApiShipment>(e =>
        {
            e.ToTable("ApiShipment", "dbo");
            e.Property(x => x.Reference).HasMaxLength(50);
            e.Property(x => x.ContentHash).HasMaxLength(32).IsFixedLength();
            e.Property(x => x.RowVer).IsRowVersion();
            e.HasMany(x => x.Bills).WithOne().HasForeignKey(x => x.ShipmentId);
        });
        b.Entity<ApiShipmentBill>(e =>
        {
            e.ToTable("ApiShipmentBill", "dbo");
            e.HasKey(x => new { x.ShipmentId, x.PackageNo });
            e.Property(x => x.BillCode).HasMaxLength(20).IsUnicode(false);
        });
        b.Entity<ApiSandboxShipment>(e =>
        {
            e.ToTable("ApiSandboxShipment", "dbo");
            e.Property(x => x.Reference).HasMaxLength(50);
            e.Property(x => x.ContentHash).HasMaxLength(32).IsFixedLength();
            e.Property(x => x.BillCode).HasMaxLength(8).IsUnicode(false)
                .HasComputedColumnSql("('T' + RIGHT('000000' + CAST(Id AS varchar(10)), 7))", stored: true);
        });
    }
}

/// <summary>Khách được bật Open API (1 dòng / khách). Status: 1 hoạt động · 2 tạm khóa.</summary>
internal sealed class ApiClient
{
    public const byte Active = 1;
    public const byte Suspended = 2;

    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string Account { get; set; } = "";
    public byte Status { get; set; } = Active;
    public bool IssueBill { get; set; } = true;
    public short RatePerMinute { get; set; } = 120;
    public string AgreementNo { get; set; } = "";
    public DateOnly AgreementDate { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    /// <summary>Mật khẩu đăng nhập trang dev (dev.vietanexpress.com.vn) — PBKDF2, NULL = chưa cấp đăng nhập.</summary>
    public string? PortalPasswordHash { get; set; }
    /// <summary>Mật khẩu do quản trị đặt — khách phải đổi ở lần đăng nhập đầu.</summary>
    public bool PortalMustChange { get; set; }
    public byte[] RowVer { get; set; } = [];
    public List<ApiCredential> Credentials { get; set; } = [];
    public List<ApiClientIp> Ips { get; set; } = [];
}

/// <summary>Khóa của khách: secret mã hóa AES-GCM (<see cref="SecretCipher"/>). Status: 1 hoạt động · 0 đã thu hồi.</summary>
internal sealed class ApiCredential
{
    public const byte Active = 1;
    public const byte Revoked = 0;

    public int Id { get; set; }
    public int ClientId { get; set; }
    public byte[] SecretCipher { get; set; } = [];
    public string SecretLast4 { get; set; } = "";
    public bool IsTest { get; set; }
    public byte Status { get; set; } = Active;
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? RevokedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
}

internal sealed class ApiClientIp
{
    public int ClientId { get; set; }
    public string Cidr { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}

internal sealed class ApiRequestLog
{
    public long Id { get; set; }
    public Guid RequestId { get; set; }
    public DateTime At { get; set; }
    public int? ClientId { get; set; }
    public bool IsTest { get; set; }
    public byte EndpointId { get; set; }
    public byte ResultCodeId { get; set; }
    public short HttpStatus { get; set; }
    public int DurationMs { get; set; }
    public byte[] ClientIp { get; set; } = [];
    public int? ShipmentId { get; set; }
    public short? ItemCount { get; set; }
    public string? ErrorDetail { get; set; }
}

/// <summary>
/// Đơn tạo bằng khóa thật → dòng dbo.MaVanDon (vietanexpress). Status: 9 đang tạo (đã giữ reference, chưa xong) · 0 chờ duyệt (DRAFT) ·
/// 1 đã cấp bill · 2 đã hủy. CancelStatus: 1 chờ CS · 2 CS từ chối · 3 đã hủy.
/// </summary>
internal sealed class ApiShipment
{
    public const byte Draft = 0, Issued = 1, Cancelled = 2, Pending = 9;

    public int Id { get; set; }
    public int ClientId { get; set; }
    public string Reference { get; set; } = "";
    public byte[] ContentHash { get; set; } = [];
    public int? MaVanDonId { get; set; }
    public byte Status { get; set; } = Pending;
    public byte? CancelStatus { get; set; }
    public int? CancelContactId { get; set; }
    public int CredentialId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? IssuedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public byte[] RowVer { get; set; } = [];
    public List<ApiShipmentBill> Bills { get; set; } = [];
}

/// <summary>Số bill của đơn API — hub mỗi kiện 1 bill thì N dòng (PackageNo 1..N), còn lại 1 dòng.</summary>
internal sealed class ApiShipmentBill
{
    public int ShipmentId { get; set; }
    public short PackageNo { get; set; }
    public string BillCode { get; set; } = "";
    public int MaVanDonId { get; set; }
}

/// <summary>Đơn tạo bằng khóa thử: giữ trọn ở đây (body nén GZip — đọc được bằng DECOMPRESS), không ghi MaVanDon. Bill = "T" + 7 số.</summary>
internal sealed class ApiSandboxShipment
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public string Reference { get; set; } = "";
    public byte[] ContentHash { get; set; } = [];
    public string BillCode { get; set; } = "";
    public short Pieces { get; set; }
    /// <summary>0 chờ duyệt · 1 đã cấp bill · 2 đã hủy.</summary>
    public byte Status { get; set; }
    /// <summary>1 CREATED · 2 RECEIVED · 3 IN_TRANSIT · 4 DELIVERED · 5 CANCEL_REQUESTED · 6 CANCELLED.</summary>
    public byte TrackingStatus { get; set; } = 1;
    public byte? CancelStatus { get; set; }
    public byte[] Payload { get; set; } = [];
    public byte[]? Events { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
