using MediatR;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.Pod;

/// <summary>Xóa POD (tải nhầm bill): bỏ sự kiện khỏi hành trình, bỏ dòng POD trong HTML hành trình CMS (Order_TrackingDetail) và xóa file.</summary>
internal sealed record DeletePodCommand(string Bill) : IRequest<Result>;

internal sealed class DeletePodHandler(PodAccess access, IPodLog log, PodTrackingDetailWriter cms) : IRequestHandler<DeletePodCommand, Result>
{
    public async Task<Result> Handle(DeletePodCommand c, CancellationToken ct)
    {
        if (await access.CsAsync(ct) is null) return Result.Failure(PodErrors.CsOnly);
        if (log.Get(c.Bill) is not { } entry) return Result.Failure(PodErrors.NotFound(c.Bill));
        log.Remove(c.Bill);
        // BOD chỉ xóa khi vẫn đúng giá trị portal ghi (CS đã sửa tay ở CMS thì giữ).
        var written = PodTrackingDetail.Bod(entry);
        await cms.UpdateAsync(entry.Bill, PodTrackingDetail.Remove, bod => bod == written ? null : bod, ct);
        return Result.Success();
    }
}
