using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Open API: tạo / tạo nhiều / xem vận đơn (web/docs/OPEN_API.md 6.5–6.7).</summary>
[Route("open/v1/shipments")]
internal sealed class OpenApiShipmentsController(ILogger<OpenApiShipmentsController> logger) : OpenApiControllerBase
{
    public const int MaxBatch = 100;

    [HttpPost]
    [OpenApiEndpoint(OpenApiEndpoints.ShipmentCreate)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<OpenApiShipmentRequest>(ct);
        if (error is not null) return error;
        return From(await Sender.Send(new CreateOpenApiShipmentCommand(Key, body!), ct));
    }

    /// <summary>Mỗi đơn xử lý độc lập trong scope DI riêng: đơn lỗi không để lại dữ liệu dở trong DbContext của đơn sau.</summary>
    [HttpPost("batch")]
    [OpenApiEndpoint(OpenApiEndpoints.ShipmentBatch)]
    public async Task<IActionResult> Batch(CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<OpenApiBatchRequest>(ct);
        if (error is not null) return error;
        var shipments = body!.Shipments ?? [];
        if (shipments.Count == 0) return Invalid("shipments", "REQUIRED", "Bắt buộc, tối thiểu 1 đơn");
        if (shipments.Count > MaxBatch) return Invalid("shipments", "INVALID_VALUE", $"Tối đa {MaxBatch} đơn / request");
        Ctx.ItemCount = (short)shipments.Count;
        var duplicates = shipments.Select((s, i) => (Ref: s?.Reference?.Trim().ToUpperInvariant(), i))
            .Where(x => !string.IsNullOrEmpty(x.Ref)).GroupBy(x => x.Ref).Where(g => g.Count() > 1)
            .SelectMany(g => g.Skip(1)).Select(x => new OpenApiFieldError($"shipments[{x.i}].reference", "DUPLICATE", "Trùng reference với đơn khác trong batch"))
            .ToList();
        if (duplicates.Count > 0) return Failure(OpenApiResult.DuplicateInBatch, "2 đơn trong cùng batch trùng reference", duplicates);

        var results = new List<object>(shipments.Count);
        var succeeded = 0;
        for (var i = 0; i < shipments.Count; i++)
        {
            var item = shipments[i];
            OpenApiOutcome outcome;
            if (item is null) outcome = OpenApiOutcome.Invalid([new OpenApiFieldError("", "REQUIRED", "Đơn trống")]);
            else
            {
                try
                {
                    using var scope = HttpContext.RequestServices.CreateScope();
                    outcome = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateOpenApiShipmentCommand(Key, item), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Open API batch lỗi đơn {Index} ({RequestId})", i, Ctx.RequestIdText);
                    outcome = OpenApiOutcome.Fail(OpenApiResult.InternalError, "Lỗi máy chủ — gửi lại đơn này, báo CS kèm requestId nếu lặp lại");
                }
            }
            var ok = outcome.Result == OpenApiResult.Success;
            if (ok) succeeded++;
            results.Add(new
            {
                index = i,
                reference = item?.Reference,
                code = outcome.Result.Code,
                message = ok ? null : outcome.Message,
                data = outcome.Data,
                errors = outcome.Errors,
                warnings = outcome.Warnings
            });
        }
        return Success(new { total = shipments.Count, succeeded, failed = shipments.Count - succeeded, results });
    }

    [HttpPost("{billCode}/cancel")]
    [OpenApiEndpoint(OpenApiEndpoints.ShipmentCancel)]
    public async Task<IActionResult> Cancel(string billCode, CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<OpenApiCancelRequest>(ct);
        if (error is not null) return error;
        return From(await Sender.Send(new CancelOpenApiShipmentCommand(Key, billCode, body!), ct));
    }

    [HttpPost("draft/{id:int}/cancel")]
    [OpenApiEndpoint(OpenApiEndpoints.DraftCancel)]
    public async Task<IActionResult> CancelDraft(int id, CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<OpenApiCancelRequest>(ct);
        if (error is not null) return error;
        return From(await Sender.Send(new CancelOpenApiDraftCommand(Key, id, body!), ct));
    }

    [HttpGet("{billCode}")]
    [OpenApiEndpoint(OpenApiEndpoints.ShipmentGet)]
    public async Task<IActionResult> ByBill(string billCode, CancellationToken ct) =>
        From(await Sender.Send(new GetOpenApiShipmentQuery(Key, billCode, null, null), ct));

    [HttpGet]
    [OpenApiEndpoint(OpenApiEndpoints.ShipmentGet)]
    public async Task<IActionResult> Find(int? id, string? reference, CancellationToken ct)
    {
        if (id is null && string.IsNullOrWhiteSpace(reference)) return Invalid("id", "REQUIRED", "Gửi id, reference hoặc /shipments/{billCode}");
        return From(await Sender.Send(new GetOpenApiShipmentQuery(Key, null, id, reference), ct));
    }
}
