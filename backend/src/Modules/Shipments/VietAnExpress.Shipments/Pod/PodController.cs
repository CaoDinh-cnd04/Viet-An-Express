using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VietAnExpress.SharedKernel.Authorization;
using VietAnExpress.SharedKernel.Web;
using VietAnExpress.Shipments.Contracts;

namespace VietAnExpress.Shipments.Pod;

/// <summary>
/// POD (biên bản giao hàng) CS tải lên (09/12/2026): portal thêm sự kiện "Delivered" vào hành trình bill. Chỉ CS / quản trị Việt An;
/// khách chỉ thấy sự kiện ở trang tra cứu.
/// </summary>
[ApiVersion(1)]
[Route("api/v{version:apiVersion}/vietan/pod")]
[Tags("Đơn hàng")]
[HasPermission(ShipmentsPermissions.Pod)]
internal sealed class PodController : ApiControllerBase
{
    private const long MaxRequest = PodAccess.MaxBytes + 64 * 1024;

    /// <summary>Đọc file POD → số bill, giờ giao, người nhận, nơi giao (chưa lưu).</summary>
    [HttpPost("read")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    [ProducesResponseType<ApiResponse<PodFieldsDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Read(IFormFile? file, CancellationToken ct)
    {
        await using var stream = file?.OpenReadStream();
        return FromResult(await Sender.Send(new ReadPodCommand(stream, file?.Length ?? 0), ct));
    }

    [HttpGet("{bill}")]
    [ProducesResponseType<ApiResponse<PodDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string bill, CancellationToken ct) => FromResult(await Sender.Send(new GetPodQuery(bill), ct));

    [HttpGet("{bill}/file")]
    [Produces("application/pdf")]
    public async Task<IActionResult> File(string bill, CancellationToken ct)
    {
        var path = await Sender.Send(new GetPodFileQuery(bill), ct);
        return path.IsFailure ? Problem(path.Error) : PhysicalFile(path.Value, "application/pdf", $"POD-{bill}.pdf");
    }

    /// <summary>Lưu POD: file (lần đầu bắt buộc) + giờ giao (giờ địa phương trên POD), người nhận, nơi giao.</summary>
    [HttpPut("{bill}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxRequest)]
    [ProducesResponseType<ApiResponse<PodDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Save(string bill, [FromForm] SavePodForm form, CancellationToken ct)
    {
        await using var stream = form.File?.OpenReadStream();
        return FromResult(await Sender.Send(
            new SavePodCommand(bill, form.DeliveredAt, form.Receiver, form.Location, stream, form.File?.Length ?? 0), ct), "Đã lưu POD — hành trình bill đã cập nhật");
    }

    [HttpDelete("{bill}")]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(string bill, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeletePodCommand(bill), ct), "Đã xóa POD");
}

internal sealed class SavePodForm
{
    public IFormFile? File { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? Receiver { get; set; }
    public string? Location { get; set; }
}
