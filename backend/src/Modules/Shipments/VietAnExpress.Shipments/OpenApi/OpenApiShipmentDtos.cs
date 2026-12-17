namespace VietAnExpress.Shipments.OpenApi;

// Body POST /open/v1/shipments — web/docs/OPEN_API.md 6.5. Mọi trường nullable: thiếu trường báo REQUIRED ở OpenApiShipmentRules.

internal sealed record OpenApiShipmentRequest
{
    public string? Reference { get; init; }
    public OpenApiServiceRef? Service { get; init; }
    public string? ShipmentType { get; init; }
    public string? Description { get; init; }
    public OpenApiShipper? Shipper { get; init; }
    public OpenApiReceiver? Receiver { get; init; }
    public List<OpenApiPackage>? Packages { get; init; }
    public OpenApiInvoice? Invoice { get; init; }
}

internal sealed record OpenApiServiceRef(string? Carrier, string? Hub);

internal sealed class OpenApiShipper
{
    public string? Company { get; init; }
    public string? Contact { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Address { get; init; }
    public string? TaxId { get; init; }
    public string? OriginalShipper { get; init; }
}

internal sealed class OpenApiReceiver
{
    public string? CountryCode { get; init; }
    public string? Company { get; init; }
    public string? Contact { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? TaxId { get; init; }
    public string? IossNo { get; init; }
    public string? EoriNo { get; init; }
    public string? PostalCode { get; init; }
    public string? City { get; init; }
    public string? State { get; init; }
    public string? Address1 { get; init; }
    public string? Address2 { get; init; }
    public string? Address3 { get; init; }
}

internal sealed class OpenApiPackage
{
    public int? Quantity { get; init; }
    public decimal? WeightKg { get; init; }
    public decimal? LengthCm { get; init; }
    public decimal? WidthCm { get; init; }
    public decimal? HeightCm { get; init; }
    public string? PackageType { get; init; }
}

internal sealed class OpenApiInvoice
{
    public string? Currency { get; init; }
    public string? ExportType { get; init; }
    public string? ExportReason { get; init; }
    public decimal? ShippingFee { get; init; }
    public List<OpenApiInvoiceItem>? Items { get; init; }
}

internal sealed class OpenApiInvoiceItem
{
    public string? DescriptionEn { get; init; }
    public string? DescriptionVi { get; init; }
    public string? Manufacturer { get; init; }
    public string? OriginCountry { get; init; }
    public string? HsCode { get; init; }
    public decimal? Quantity { get; init; }
    public string? Unit { get; init; }
    public decimal? UnitPrice { get; init; }
    public int? PackageNo { get; init; }
}

/// <summary>Body POST /open/v1/shipments/batch.</summary>
internal sealed class OpenApiBatchRequest
{
    public List<OpenApiShipmentRequest?>? Shipments { get; init; }
}

/// <summary>Response data của 6.5 (tạo) — 6.7 (xem) thêm các trường của <see cref="OpenApiShipmentDetailDto"/>.</summary>
internal sealed record OpenApiShipmentDto(
    int Id,
    string Reference,
    string Status,
    string? BillCode,
    IReadOnlyList<string> BillCodes,
    bool Duplicated,
    OpenApiServiceRef Service,
    int Pieces,
    decimal GrossWeightKg,
    decimal VolumetricWeightKg,
    decimal ChargeableWeightKg,
    string? RemoteArea,
    string? TrackingUrl,
    string CreatedAt);

/// <summary>GET /open/v1/shipments — đơn như lúc tạo + trạng thái.</summary>
internal sealed record OpenApiShipmentDetailDto(
    int Id,
    string Reference,
    string Status,
    string? BillCode,
    IReadOnlyList<string> BillCodes,
    string? TrackingStatus,
    string? SentAt,
    string? DeliveredAt,
    string? CancelledAt,
    object? CancelRequest,
    string? ConnectAwb,
    int Pieces,
    decimal GrossWeightKg,
    decimal ChargeableWeightKg,
    string? TrackingUrl,
    string CreatedAt,
    OpenApiServiceRef Service,
    string ShipmentType,
    string Description,
    OpenApiShipper Shipper,
    OpenApiReceiver Receiver,
    IReadOnlyList<OpenApiPackage> Packages,
    OpenApiInvoice? Invoice);

/// <summary>Kết quả 1 use case Open API: mã kết quả + data hoặc lỗi (controller bọc thành khung response).</summary>
internal sealed record OpenApiOutcome(
    OpenApiResult Result,
    string Message,
    object? Data = null,
    IReadOnlyList<OpenApiFieldError>? Errors = null,
    IReadOnlyList<OpenApiFieldError>? Warnings = null,
    int? ShipmentId = null)
{
    public static OpenApiOutcome Ok(object data, IReadOnlyList<OpenApiFieldError>? warnings = null, int? shipmentId = null) =>
        new(OpenApiResult.Success, "Thành công", data, Warnings: warnings is { Count: > 0 } ? warnings : null, ShipmentId: shipmentId);

    public static OpenApiOutcome Fail(OpenApiResult result, string message, params OpenApiFieldError[] errors) =>
        new(result, message, Errors: errors.Length > 0 ? errors : null);

    public static OpenApiOutcome Invalid(IReadOnlyList<OpenApiFieldError> errors) =>
        new(OpenApiResult.ValidationError, "Dữ liệu không hợp lệ", Errors: errors);
}
