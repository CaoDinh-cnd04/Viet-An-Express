using MediatR;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.Pod;

/// <summary>POD của 1 bill (CS): thông tin đã lưu; null = chưa có.</summary>
internal sealed record GetPodQuery(string Bill) : IRequest<Result<PodDto?>>;

internal sealed class GetPodHandler(PodAccess access, IPodLog log) : IRequestHandler<GetPodQuery, Result<PodDto?>>
{
    public async Task<Result<PodDto?>> Handle(GetPodQuery q, CancellationToken ct)
    {
        if (await access.CsAsync(ct) is null) return Result.Failure<PodDto?>(PodErrors.CsOnly);
        return log.Get(q.Bill) is { } entry ? PodDto.From(entry) : Result.Success<PodDto?>(null);
    }
}
