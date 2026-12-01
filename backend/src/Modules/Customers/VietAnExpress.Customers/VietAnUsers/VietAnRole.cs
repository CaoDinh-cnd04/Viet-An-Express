using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VietAnExpress.SharedKernel.Persistence;

namespace VietAnExpress.Customers.VietAnUsers;

/// <summary>Vai trò nhân viên của hệ thống cũ / CMS — <c>dbo.ACL_ROLES</c> (Administrator, ALL, Sale, CS, Accounting…); portal chỉ đọc.</summary>
internal sealed class VietAnRole
{
    public int Id { get; init; }
    public bool? Deleted { get; init; }
    public string? Name { get; init; }
}

/// <summary>Nhân viên ↔ vai trò — <c>dbo.ACL_ROLES_USERS</c> (ROLE_ID → ACL_ROLES.ID, USER_ID → USERS.ID); portal chỉ đọc.</summary>
internal sealed class VietAnRoleUser
{
    public int Id { get; init; }
    public bool? Deleted { get; init; }
    public int? RoleId { get; init; }
    public int? UserId { get; init; }
}

/// <summary>Quy tắc vai trò. Hàm thuần — có test.</summary>
internal static class VietAnRoles
{
    // ACL_ROLES.NAME, không phân biệt hoa thường.
    public const string Administrator = "Administrator";
    public const string Cs = "CS";
    public const string Sale = "Sale";
    public const string Sales = "Sales";

    /// <summary>
    /// Xem mọi khách (09/11/2026 người dùng chốt): chỉ sale bị giới hạn theo Staff_ID, kể cả sale có vai trò ALL (quyền menu CMS).
    /// Administrator / CS luôn xem hết, kể cả khi kiêm sale. Chưa có vai trò nào (laptop chưa nạp bảng ACL) thì không mở hết.
    /// </summary>
    public static bool SeesAllCustomers(IEnumerable<string?> roleNames)
    {
        var roles = roleNames.Where(n => !string.IsNullOrWhiteSpace(n)).ToList();
        if (roles.Count == 0) return false;
        return Has(roles, Administrator) || Has(roles, Cs) || !(Has(roles, Sale) || Has(roles, Sales));
    }

    /// <summary>Vai trò Administrator — xem đơn không giới hạn thời gian (01/12/2026).</summary>
    public static bool IsAdministrator(IEnumerable<string?> roleNames) => Has(roleNames, Administrator);

    /// <summary>CS được giao khách qua TCustomer.SubTer; sale và vai trò khác chỉ theo Staff_ID.</summary>
    public static bool UsesSubTer(IEnumerable<string?> roleNames) => Has(roleNames, Cs);

    private static bool Has(IEnumerable<string?> roles, string role) =>
        roles.Any(n => string.Equals(n?.Trim(), role, StringComparison.OrdinalIgnoreCase));
}

internal sealed class VietAnRoleConfiguration : IEntityTypeConfiguration<VietAnRole>
{
    public void Configure(EntityTypeBuilder<VietAnRole> b)
    {
        b.ToTable("ACL_ROLES", "dbo", t => t.LegacyTable());
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("ID");
        b.Property(x => x.Deleted).HasColumnName("DELETED");
        b.Property(x => x.Name).HasColumnName("NAME");
    }
}

internal sealed class VietAnRoleUserConfiguration : IEntityTypeConfiguration<VietAnRoleUser>
{
    public void Configure(EntityTypeBuilder<VietAnRoleUser> b)
    {
        b.ToTable("ACL_ROLES_USERS", "dbo", t => t.LegacyTable());
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("ID");
        b.Property(x => x.Deleted).HasColumnName("DELETED");
        b.Property(x => x.RoleId).HasColumnName("ROLE_ID");
        b.Property(x => x.UserId).HasColumnName("USER_ID");
    }
}
