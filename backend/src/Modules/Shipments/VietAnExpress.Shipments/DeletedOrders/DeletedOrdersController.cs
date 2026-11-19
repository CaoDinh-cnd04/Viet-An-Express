using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Web;
using VietAnExpress.Shipments.Contracts;
using VietAnExpress.Shipments.Orders;

namespace VietAnExpress.Shipments.DeletedOrders;

/// <summary>
/// Đơn đã xóa (12/11/2026, MaVanDon.Status = 2). Khách xem / copy / gửi hỗ trợ; xóa và khôi phục chỉ nhân viên Việt An
/// (quyền vietan.orders — mọi nhân viên). <c>/orders/…</c> = khách đang đăng nhập / đang làm thay; <c>/vietan/orders/…</c> = mọi khách phụ trách.
/// </summary>
[ApiVersion(1)]
[Route("api/v{version:apiVersion}")]
[Tags("Đơn hàng")]
internal sealed class DeletedOrdersController : ApiControllerBase
{
    private const string DeletedMessage = "Đã xóa đơn — xem lại ở mục Đơn đã xóa";

    [HttpGet("orders/deleted")]
    [HasPermission(ShipmentsPermissions.View)]
    [ProducesResponseType<OrderListResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] DeletedOrdersQuery q, CancellationToken ct) => ListAsync(q, managed: false, ct);

    [HttpGet("vietan/orders/deleted")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<OrderListResponse>(StatusCodes.Status200OK)]
    public Task<IActionResult> ManagedList([FromQuery] DeletedOrdersQuery q, CancellationToken ct) => ListAsync(q, managed: true, ct);

    [HttpGet("orders/deleted/{bill}")]
    [HasPermission(ShipmentsPermissions.View)]
    [ProducesResponseType<ApiResponse<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string bill, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetOrderQuery(bill, Deleted: true), ct));

    [HttpGet("vietan/orders/deleted/{bill}")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<ApiResponse<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ManagedGet(string bill, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetOrderQuery(bill, Managed: true, Deleted: true), ct));

    /// <summary>Xóa đơn chưa đi của khách đang làm thay — body <c>{ reason }</c> bắt buộc.</summary>
    [HttpPost("orders/{bill}/delete")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<ApiMessage>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(string bill, DeleteOrderRequest? body, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteOrderCommand(bill, body?.Reason), ct), DeletedMessage);

    /// <summary>Xóa đơn chưa đi ở trang Đơn các khách hàng — body <c>{ reason }</c> bắt buộc.</summary>
    [HttpPost("vietan/orders/{bill}/delete")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<ApiMessage>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ManagedDelete(string bill, DeleteOrderRequest? body, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteOrderCommand(bill, body?.Reason, Managed: true), ct), DeletedMessage);

    [HttpPost("orders/deleted/{bill}/restore")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<ApiMessage>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Restore(string bill, CancellationToken ct) =>
        FromResult(await Sender.Send(new RestoreOrderCommand(bill), ct), "Đã khôi phục đơn");

    [HttpPost("vietan/orders/deleted/{bill}/restore")]
    [HasPermission(ShipmentsPermissions.ManagedOrders)]
    [ProducesResponseType<ApiMessage>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ManagedRestore(string bill, CancellationToken ct) =>
        FromResult(await Sender.Send(new RestoreOrderCommand(bill, Managed: true), ct), "Đã khôi phục đơn");

    private async Task<IActionResult> ListAsync(DeletedOrdersQuery q, bool managed, CancellationToken ct) =>
        Ok(await Sender.Send(new GetOrdersQuery(q.Q, q.SearchField, null, q.Type, q.FromDate, q.ToDate, null, null,
            q.Page, q.PageSize, q.SortBy, q.SortDir, Managed: managed, Deleted: true), ct));
}

internal sealed record DeleteOrderRequest(string? Reason);

/// <summary>Tham số lọc của danh sách đơn đã xóa (giống Đơn hàng của tôi, bỏ trạng thái / cân).</summary>
internal sealed record DeletedOrdersQuery(
    string? Q, string? SearchField, string? Type, DateOnly? FromDate, DateOnly? ToDate,
    int? Page, int? PageSize, string? SortBy, string? SortDir);
