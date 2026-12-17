using VietAnExpress.Customers.Contracts;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;

namespace VietAnExpress.Shipments.Pod;

internal static class PodErrors
{
    public static readonly Error CsOnly = Error.Forbidden("POD_CS_ONLY", "Chỉ CS / quản trị Việt An được tải và xem POD");
    public static readonly Error NotPdf = Error.Validation("POD_NOT_PDF", "File POD phải là PDF");
    public static readonly Error TooLarge = Error.Validation("POD_TOO_LARGE", "File POD tối đa 10 MB");
    public static readonly Error BadBill = Error.Validation("POD_BILL_INVALID", "Số bill không hợp lệ");
    public static readonly Error MissingFields = Error.Validation("POD_FIELDS_REQUIRED", "Nhập giờ giao và người nhận");
    public static readonly Error FileRequired = Error.Validation("POD_FILE_REQUIRED", "Chọn file POD (PDF)");
    public static Error BillNotFound(string bill) => Error.NotFound("POD_BILL_NOT_FOUND", $"Không tìm thấy bill {bill} trong hệ thống (kho chưa nhận)");
    public static Error NotFound(string bill) => Error.NotFound("POD_NOT_FOUND", $"Bill {bill} chưa có POD");
}

/// <summary>Chỉ CS / quản trị (vai trò CS hoặc Administrator — như quyền gán nhân viên phụ trách) tải / xem / xóa POD; khách chỉ thấy sự kiện trong hành trình.</summary>
internal sealed class PodAccess(ICurrentUser user, ICustomersApi customers)
{
    public const int MaxBytes = 10 * 1024 * 1024;

    public async Task<VietAnUserLogin?> CsAsync(CancellationToken ct) =>
        user.VietAnUserId is { } id && await customers.GetVietAnUserAsync(id, ct) is { CanAssignManager: true } agent ? agent : null;

    /// <summary>Đọc file tải lên, kiểm tra là PDF ("%PDF") và không quá 10 MB.</summary>
    public static async Task<Result<byte[]>> ReadPdfAsync(Stream? file, long length, CancellationToken ct)
    {
        if (file is null || length == 0) return Result.Failure<byte[]>(PodErrors.FileRequired);
        if (length > MaxBytes) return Result.Failure<byte[]>(PodErrors.TooLarge);
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        return bytes.Length >= 4 && bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F' ? bytes : Result.Failure<byte[]>(PodErrors.NotPdf);
    }
}
