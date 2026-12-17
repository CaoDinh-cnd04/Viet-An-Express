using MediatR;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.Pod;

/// <summary>CS chọn file POD → đọc sẵn số bill, giờ giao, người nhận, nơi giao để điền form (chưa lưu). Không đọc được thì các ô trống, CS tự gõ.</summary>
internal sealed record ReadPodCommand(Stream? File, long Length) : IRequest<Result<PodFieldsDto>>;

internal sealed record PodFieldsDto(string? Bill, bool Delivered, string? DeliveredAt, string? Receiver, string? Location);

internal sealed class ReadPodHandler(PodAccess access) : IRequestHandler<ReadPodCommand, Result<PodFieldsDto>>
{
    public async Task<Result<PodFieldsDto>> Handle(ReadPodCommand cmd, CancellationToken ct)
    {
        if (await access.CsAsync(ct) is null) return Result.Failure<PodFieldsDto>(PodErrors.CsOnly);
        var pdf = await PodAccess.ReadPdfAsync(cmd.File, cmd.Length, ct);
        if (pdf.IsFailure) return Result.Failure<PodFieldsDto>(pdf.Error);
        var f = PodTextParser.Parse(Text(pdf.Value));
        return new PodFieldsDto(f.Bill, f.Delivered, f.DeliveredAt?.ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture),
            f.Receiver, f.Location);
    }

    /// <summary>Chữ các trang theo thứ tự đọc (có xuống dòng); PDF hỏng / chỉ có ảnh → rỗng.</summary>
    private static string Text(byte[] pdf)
    {
        try
        {
            using var doc = PdfDocument.Open(pdf);
            return string.Join('\n', doc.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)));
        }
        catch (Exception)
        {
            return "";
        }
    }
}
