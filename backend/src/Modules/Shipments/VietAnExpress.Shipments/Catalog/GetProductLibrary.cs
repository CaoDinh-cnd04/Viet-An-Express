using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Catalog;

/// <param name="Q">Từ khóa tìm (tên EN / VN / mã HS) — chỉ dùng khi thư viện lấy của nhiều khách (<see cref="GetProductLibraryHandler"/>).</param>
internal sealed record GetProductLibraryQuery(string? Q = null) : IRequest<IReadOnlyList<SavedProductDto>>
{
    public const int MaxProducts = 300;

    /// <summary>Thư viện của nhiều khách (nhân viên Việt An làm khách mới): hiện tối đa 30 mặt hàng, còn lại tìm theo từ khóa.</summary>
    public const int MaxSharedProducts = 30;

    /// <summary>Số dòng hàng gần nhất được xét — đủ cho khách gửi thường xuyên, không quét cả bảng.</summary>
    public const int ScanLines = 3000;

    public const int QueryMaxLength = 100;
}

/// <summary>
/// Thư viện mặt hàng gom từ dòng invoice đã khai (dbo.MaVanDon_ChiTietHang):
/// - khách / tài khoản con, nhân viên Việt An làm thay khách cũ: mặt hàng của khách đó (như trước);
/// - nhân viên Việt An làm khách mới (20/11/2026): mặt hàng của mọi khách trong phạm vi nhân viên (sale: khách mình phụ trách,
///   quản trị / CS: mọi khách) — chỉ 30 mặt hàng gần nhất, tìm theo từ khóa để lấy thêm (tránh sổ quá nhiều dữ liệu).
/// Yêu thích: nhân viên Việt An theo tài khoản nhân viên, khách theo khách; mặt hàng khách đã xóa khỏi thư viện thì ẩn.
/// </summary>
internal sealed class GetProductLibraryHandler(ShipmentsDbContext db, OrderAccess access, ICurrentUser user, ICustomersApi customers)
    : IRequestHandler<GetProductLibraryQuery, IReadOnlyList<SavedProductDto>>
{
    public async Task<IReadOnlyList<SavedProductDto>> Handle(GetProductLibraryQuery q, CancellationToken ct)
    {
        // Khách mới chưa lưu (08/12/2026): phiên nhân viên chưa có CustomerID — cũng là khách mới.
        var shared = user.VietAnUserId is not null
            && (user.CustomerId is not { } current || (await customers.GetByIdAsync(current, ct))?.IsNew == true);
        var orders = access.Apply(db.LegacyOrders.AsNoTracking(), await access.ScopeAsync(shared, ct));
        var lines = db.LegacyInvoiceLines.AsNoTracking().Where(l => l.OrderId != null && orders.Any(o => o.Id == l.OrderId));
        if (shared && q.Q?.Trim() is { Length: > 0 } text)
        {
            var term = text.Length > GetProductLibraryQuery.QueryMaxLength ? text[..GetProductLibraryQuery.QueryMaxLength] : text;
            lines = lines.Where(l => l.DescriptionEn!.Contains(term) || l.DescriptionVi!.Contains(term) || l.HsCode!.Contains(term));
        }
        var scanned = await lines.OrderByDescending(l => l.Id).Take(GetProductLibraryQuery.ScanLines).ToListAsync(ct);
        return ProductLibrary.Build(scanned, shared ? GetProductLibraryQuery.MaxSharedProducts : GetProductLibraryQuery.MaxProducts,
            await MarksAsync(shared, ct));
    }

    /// <summary>Đã xóa: theo khách đang làm (thư viện nhiều khách thì không áp). Yêu thích: nhân viên Việt An theo nhân viên.</summary>
    private async Task<IReadOnlyDictionary<string, ProductMark>?> MarksAsync(bool shared, CancellationToken ct)
    {
        var customerMarks = !shared && user.CustomerId is { } customerId
            ? await db.CatalogMarks.AsNoTracking()
                .Where(m => m.CustomerId == customerId && m.Kind == CatalogMark.Product)
                .ToDictionaryAsync(m => m.Key, m => new ProductMark(m.IsFavorite, m.IsDeleted), ct)
            : [];
        if (user.VietAnUserId is not { } agentId) return customerMarks;
        var staffFavorites = await db.CatalogMarks.AsNoTracking()
            .Where(m => m.CustomerId == agentId && m.Kind == CatalogMark.StaffProduct && m.IsFavorite)
            .Select(m => m.Key).ToListAsync(ct);
        return ProductLibrary.StaffMarks(customerMarks, staffFavorites);
    }
}
