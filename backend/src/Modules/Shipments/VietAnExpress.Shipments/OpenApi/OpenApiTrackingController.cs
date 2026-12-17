using Microsoft.AspNetCore.Mvc;

namespace VietAnExpress.Shipments.OpenApi;

/// <summary>Open API: tra hành trình (OPEN_API.md 6.9) và giả lập hành trình đơn khóa thử (6.11).</summary>
[Route("open/v1")]
internal sealed class OpenApiTrackingController : OpenApiControllerBase
{
    [HttpGet("tracking/{billCode}")]
    [OpenApiEndpoint(OpenApiEndpoints.TrackingGet)]
    public async Task<IActionResult> One(string billCode, CancellationToken ct)
    {
        var results = await Sender.Send(new GetOpenApiTrackingQuery(Key, [billCode]), ct);
        return results.Count == 0 ? Invalid("billCode", "REQUIRED", "Bắt buộc") : From(results[0].Outcome);
    }

    public sealed record BatchRequest(List<string>? BillCodes);

    [HttpPost("tracking/batch")]
    [OpenApiEndpoint(OpenApiEndpoints.TrackingBatch)]
    public async Task<IActionResult> Batch(CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<BatchRequest>(ct);
        if (error is not null) return error;
        var bills = (body!.BillCodes ?? []).Where(b => !string.IsNullOrWhiteSpace(b)).ToList();
        if (bills.Count == 0) return Invalid("billCodes", "REQUIRED", "Bắt buộc");
        if (bills.Count > GetOpenApiTrackingHandler.MaxBills) return Invalid("billCodes", "INVALID_VALUE", $"Tối đa {GetOpenApiTrackingHandler.MaxBills} bill / request");
        Ctx.ItemCount = (short)bills.Count;
        var results = await Sender.Send(new GetOpenApiTrackingQuery(Key, bills), ct);
        return Success(new
        {
            results = results.Select(r => r.Outcome.Result == OpenApiResult.Success
                ? (object)new { billCode = r.Bill, code = r.Outcome.Result.Code, data = r.Outcome.Data }
                : new { billCode = r.Bill, code = r.Outcome.Result.Code, message = r.Outcome.Message })
        });
    }

    [HttpPost("sandbox/shipments/{billCode}/events")]
    [OpenApiEndpoint(OpenApiEndpoints.SandboxEvents)]
    public async Task<IActionResult> SandboxEvent(string billCode, CancellationToken ct)
    {
        var (body, error) = await ReadJsonAsync<SandboxEventRequest>(ct);
        if (error is not null) return error;
        return From(await Sender.Send(new AddSandboxEventCommand(Key, billCode, body!), ct));
    }
}
