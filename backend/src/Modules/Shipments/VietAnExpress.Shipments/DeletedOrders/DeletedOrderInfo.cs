using System.Globalization;
using VietAnExpress.Customers.Contracts;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>Gắn ngày / người / lý do xóa vào dòng đơn của mục "Đơn đã xóa".</summary>
internal sealed class DeletedOrderInfo(IDeletedOrderLog log, ICustomersApi customers)
{
    public async Task<IReadOnlyList<OrderDto>> AttachAsync(IReadOnlyList<(LegacyOrder Order, OrderDto Dto)> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var missing = rows.Where(r => log.Get(r.Order.Id)?.ByName is null && r.Order.ModifyUser is > 0)
            .Select(r => r.Order.ModifyUser!.Value).Distinct().ToList();
        IReadOnlyDictionary<int, string> names = missing.Count == 0 ? new Dictionary<int, string>() : await customers.GetVietAnUserNamesAsync(missing, ct);
        return [.. rows.Select(r => r.Dto with { Deleted = Describe(r.Order, log.Get(r.Order.Id), names) })];
    }

    /// <summary>Có nhật ký → giờ xóa + tên + lý do; không (mất file) → ngày ở ModifyDate, tên theo ModifyUser. Hàm thuần — có test.</summary>
    internal static OrderDeletedDto Describe(LegacyOrder o, DeletedOrderEntry? entry, IReadOnlyDictionary<int, string> names)
    {
        var at = entry is not null
            ? entry.At.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
            : o.ModifyDate?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";
        var by = entry?.ByName ?? (o.ModifyUser is { } id ? names.GetValueOrDefault(id) : null);
        return new OrderDeletedDto(at, by, entry?.Reason);
    }
}
