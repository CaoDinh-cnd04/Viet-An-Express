using MediatR;
using VietAnExpress.Identity.Contracts;

namespace VietAnExpress.Identity.Support;

/// <summary>
/// "Yêu cầu mở môi trường thật" trên trang dev Open API = yêu cầu hỗ trợ thường (TContact, email báo nhân viên phụ trách);
/// quản trị kiểm tra đơn thử rồi cấp khóa thật ở CRM (tab Open API).
/// </summary>
internal sealed class OpenApiSupportRequests(ISender sender) : IOpenApiSupportRequests
{
    public const string Topic = "Open API";

    public async Task<string?> RequestLiveAsync(string account, string? note, CancellationToken ct)
    {
        var text = $"Khách đã thử Open API ở Sandbox, đề nghị mở môi trường thật cho tài khoản {account}.";
        if (note?.Trim() is { Length: > 0 } n) text += $"\nGhi chú của khách: {n[..Math.Min(n.Length, 1000)]}";
        var created = await sender.Send(new CreateSupportRequestCommand(new NewSupportRequest(
            SupportRequestKind.Support, null, null, null, Topic, $"Yêu cầu mở Open API thật ({account})", "mid", text, null, null)), ct);
        return created.IsSuccess ? created.Value.Id : null;
    }
}
