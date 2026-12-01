using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VietAnExpress.SharedKernel.Application;
using VietAnExpress.SharedKernel.Results;
using VietAnExpress.Shipments.Catalog;
using VietAnExpress.Shipments.Drafts;
using VietAnExpress.Shipments.Geo;
using VietAnExpress.Shipments.OrderData;
using VietAnExpress.Shipments.Orders;
using VietAnExpress.Shipments.Shared;

namespace VietAnExpress.Shipments.Import;

/// <summary>
/// 1 dòng kết quả: số liệu xem trước + lỗi / cảnh báo; <see cref="Bill"/> có khi đã tạo đơn.
/// <see cref="Payload"/> = đơn đã đọc từ dòng Excel, cùng dạng payload đơn nháp — để "Xem chi tiết" trước khi tạo (23/11/2026).
/// </summary>
internal sealed record ImportRowDto(
    int Line, string Ref, string Type, string Consignee, string CountryCode, string Country, string City,
    int Pieces, decimal WeightKg, decimal ChargeableKg, decimal Value, string Currency, int Products,
    IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings, string? Bill, JsonElement? Payload = null);

/// <param name="DraftIds">Lưu nháp từ Excel: mã các đơn nháp vừa tạo (trang Đơn nháp tô nổi các đơn này, 23/11/2026).</param>
internal sealed record ImportResultDto(int Total, int Valid, int Invalid, int Created, IReadOnlyList<ImportRowDto> Rows,
    IReadOnlyList<string>? DraftIds = null);
