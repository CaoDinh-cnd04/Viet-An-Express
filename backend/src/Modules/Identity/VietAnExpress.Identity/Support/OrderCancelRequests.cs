using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.Identity.Contracts;
using VietAnExpress.Identity.Shared;

namespace VietAnExpress.Identity.Support;

/// <summary>
/// Open API hủy đơn đã cấp bill = yêu cầu hỗ trợ chủ đề "Yêu cầu xóa đơn" — giống nút "Yêu cầu xóa đơn" của khách trên portal
/// (web features/support DELETE_REQUEST_TOPIC): CS nhận email, xóa ở "Đơn đã xóa" hoặc trả lời từ chối.
/// </summary>
internal sealed class OrderCancelRequests(ISender sender, IdentityDbContext db) : IOrderCancelRequests
{
    public const string Topic = "Yêu cầu xóa đơn";

    public async Task<OrderCancelRequestInfo?> CreateAsync(string bill, string reason, CancellationToken ct)
    {
        var text = $"Khách yêu cầu hủy đơn qua Open API. Lý do: {reason.Trim()}";
        var created = await sender.Send(new CreateSupportRequestCommand(new NewSupportRequest(
            SupportRequestKind.Support, bill, null, null, Topic, $"Hủy đơn {bill} (Open API)", "high", text, null, null)), ct);
        if (created.IsFailure || SupportRequest.ParseCode(created.Value.Id) is not { } id) return null;
        return (await GetAsync([id], ct)).GetValueOrDefault(id);
    }

    public async Task<IReadOnlyDictionary<int, OrderCancelRequestInfo>> GetAsync(IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<int, OrderCancelRequestInfo>();
        var rows = await db.SupportRequests.AsNoTracking().Where(t => ids.Contains(t.Id)).ToListAsync(ct);
        return rows.ToDictionary(t => t.Id, t =>
        {
            var (_, thread) = SupportThread.Parse(t.Description);
            var reply = thread.LastOrDefault(m => m.From == SupportThread.FromCs)?.Text;
            return new OrderCancelRequestInfo(t.Id, t.Code, t.Status == SupportRequestStatus.Done, t.CreatedAt, reply);
        });
    }
}
