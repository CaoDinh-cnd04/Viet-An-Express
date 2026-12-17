namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Mã endpoint ghi nhật ký — trùng bảng dbo.ApiEndpoint (script create-vietan-openapi.sql).</summary>
internal static class OpenApiEndpoints
{
    public const byte Unknown = 0, Ping = 1, Services = 2, Countries = 3, Postal = 4,
        ShipmentCreate = 5, ShipmentBatch = 6, ShipmentGet = 7, LabelCreate = 8, LabelView = 9,
        TrackingGet = 10, TrackingBatch = 11, ShipmentCancel = 12, DraftCancel = 13, SandboxEvents = 14,
        DevLogin = 15, DevSecretView = 16;
}

/// <summary>Mã kết quả trả khách (web/docs/OPEN_API.md mục 7) — Id trùng bảng dbo.ApiResultCode.</summary>
internal sealed record OpenApiResult(byte Id, string Code, int Status)
{
    public static readonly OpenApiResult Success = new(1, "SUCCESS", 200);
    public static readonly OpenApiResult ValidationError = new(2, "VALIDATION_ERROR", 400);
    public static readonly OpenApiResult InvalidJson = new(3, "INVALID_JSON", 400);
    public static readonly OpenApiResult DuplicateInBatch = new(4, "DUPLICATE_IN_BATCH", 400);
    public static readonly OpenApiResult AccountInvalid = new(5, "ACCOUNT_INVALID", 401);
    public static readonly OpenApiResult SignatureInvalid = new(6, "SIGNATURE_INVALID", 401);
    public static readonly OpenApiResult TimestampExpired = new(7, "TIMESTAMP_EXPIRED", 401);
    public static readonly OpenApiResult NonceReused = new(8, "NONCE_REUSED", 401);
    public static readonly OpenApiResult IpNotAllowed = new(9, "IP_NOT_ALLOWED", 403);
    public static readonly OpenApiResult ApiDisabled = new(10, "API_DISABLED", 403);
    public static readonly OpenApiResult NotFound = new(11, "NOT_FOUND", 404);
    public static readonly OpenApiResult ReferenceConflict = new(12, "REFERENCE_CONFLICT", 409);
    public static readonly OpenApiResult AlreadyShipped = new(13, "ALREADY_SHIPPED", 409);
    public static readonly OpenApiResult CancelPending = new(14, "CANCEL_PENDING", 409);
    public static readonly OpenApiResult AlreadyCancelled = new(15, "ALREADY_CANCELLED", 409);
    public static readonly OpenApiResult NotIssued = new(16, "NOT_ISSUED", 409);
    public static readonly OpenApiResult PayloadTooLarge = new(17, "PAYLOAD_TOO_LARGE", 413);
    public static readonly OpenApiResult ServiceNotFound = new(18, "SERVICE_NOT_FOUND", 422);
    public static readonly OpenApiResult ServiceNotAvailable = new(19, "SERVICE_NOT_AVAILABLE", 422);
    public static readonly OpenApiResult PostcodeNotServed = new(20, "POSTCODE_NOT_SERVED", 422);
    public static readonly OpenApiResult CurrencyMismatch = new(21, "CURRENCY_MISMATCH", 422);
    public static readonly OpenApiResult InvoiceRequired = new(22, "INVOICE_REQUIRED", 422);
    public static readonly OpenApiResult PackageNoRequired = new(23, "PACKAGE_NO_REQUIRED", 422);
    public static readonly OpenApiResult ShipperProfileIncomplete = new(24, "SHIPPER_PROFILE_INCOMPLETE", 422);
    public static readonly OpenApiResult RateLimited = new(25, "RATE_LIMITED", 429);
    public static readonly OpenApiResult InternalError = new(26, "INTERNAL_ERROR", 500);
    public static readonly OpenApiResult ServiceUnavailable = new(27, "SERVICE_UNAVAILABLE", 503);
}
