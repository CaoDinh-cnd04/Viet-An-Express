using MediatR;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.Pod;

/// <summary>File PDF của POD (CS mở xem / tải về).</summary>
internal sealed record GetPodFileQuery(string Bill) : IRequest<Result<string>>;

internal sealed class GetPodFileHandler(PodAccess access, IPodLog log) : IRequestHandler<GetPodFileQuery, Result<string>>
{
    public async Task<Result<string>> Handle(GetPodFileQuery q, CancellationToken ct)
    {
        if (await access.CsAsync(ct) is null) return Result.Failure<string>(PodErrors.CsOnly);
        return log.FilePath(q.Bill) is { } path ? path : Result.Failure<string>(PodErrors.NotFound(q.Bill));
    }
}
