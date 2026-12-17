using MediatR;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.Shipments.Tracking;

namespace VietAnExpress.Shipments.Pod;

/// <summary>
/// Lưu POD của 1 bill: file PDF (bắt buộc lần đầu, lần sau không chọn thì giữ file cũ) + giờ giao, người nhận, nơi giao CS đã xem lại.
/// Bill phải có trong dbo.Orders (kho đã nhận) — hành trình đọc từ bảng đó.
/// </summary>
internal sealed record SavePodCommand(string Bill, DateTime? DeliveredAt, string? Receiver, string? Location, Stream? File, long Length)
    : IRequest<Result<PodDto>>;

internal sealed class SavePodHandler(PodAccess access, IPodLog log, OrderTrackingReader orders, PodTrackingDetailWriter cms, TimeProvider clock)
    : IRequestHandler<SavePodCommand, Result<PodDto>>
{
    public async Task<Result<PodDto>> Handle(SavePodCommand cmd, CancellationToken ct)
    {
        if (await access.CsAsync(ct) is not { } cs) return Result.Failure<PodDto>(PodErrors.CsOnly);
        if (PodLog.Key(cmd.Bill) is not { } bill) return Result.Failure<PodDto>(PodErrors.BadBill);
        var receiver = cmd.Receiver?.Trim() ?? "";
        if (cmd.DeliveredAt is not { } at || receiver.Length == 0) return Result.Failure<PodDto>(PodErrors.MissingFields);
        if (!(await orders.FindAsync([bill], ct)).ContainsKey(bill)) return Result.Failure<PodDto>(PodErrors.BillNotFound(bill));

        var location = cmd.Location?.Trim() is { Length: > 0 } l ? l[..Math.Min(l.Length, 150)] : null;
        var entry = new PodEntry(bill, at, receiver[..Math.Min(receiver.Length, 150)], location, cs.Id, cs.UserName,
            VietnamTime.ToVietnam(clock.GetUtcNow()).DateTime);
        if (cmd.File is not null && cmd.Length > 0)
        {
            var pdf = await PodAccess.ReadPdfAsync(cmd.File, cmd.Length, ct);
            if (pdf.IsFailure) return Result.Failure<PodDto>(pdf.Error);
            log.Save(entry, pdf.Value);
        }
        else if (log.FilePath(bill) is null) return Result.Failure<PodDto>(PodErrors.FileRequired);
        else log.Update(entry);
        // Ghi luôn vào HTML hành trình của CMS (Order_TrackingDetail) — CMS / trang tracking cũ thấy POD như CS gõ tay.
        // Cột POD của CMS (Orders.BOD) = giờ giao + người ký; ghi đè giá trị cũ (POD CS tải lên là bằng chứng giao hàng).
        var cmsUpdated = await cms.UpdateAsync(bill, detail => PodTrackingDetail.Merge(detail, entry), _ => PodTrackingDetail.Bod(entry), ct);
        return PodDto.From(entry) with { CmsUpdated = cmsUpdated };
    }
}

/// <param name="CmsUpdated">Chỉ khi lưu: false = chưa ghi được vào Order_TrackingDetail (CMS / tracking cũ chưa thấy), portal vẫn đã lưu.</param>
internal sealed record PodDto(string Bill, string DeliveredAt, string Receiver, string? Location, string? UploadedBy, string UploadedAt,
    bool? CmsUpdated = null)
{
    public static PodDto From(PodEntry e) => new(e.Bill, e.DeliveredAt.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture),
        e.Receiver, e.Location, e.ByName, e.UploadedAt.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture));
}
