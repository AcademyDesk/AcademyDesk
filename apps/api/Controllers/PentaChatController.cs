using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using System.Security.Cryptography;

namespace AcademyDesk.Api.Controllers;

[ApiController, Authorize]
[Route("api/academies/{academyId:guid}/penta/chat")]
public sealed partial class PentaChatController(PentaMiniOrchestrator chat, PentaFinanceReadService finance,
    ILogger<PentaChatController> logger) : ControllerBase
{
    [HttpGet("health")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult> Health(Guid academyId, CancellationToken token) => Result(await chat.HealthAsync(User, academyId, token));
    [HttpPost("conversations"), RequestSizeLimit(1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> Create(Guid academyId, CancellationToken token) => Safely(() => chat.CreateAsync(User, academyId, token));
    [HttpPost("conversations/{conversationId:guid}/turns"), RequestSizeLimit(12 * 1024)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> Turn(Guid academyId, Guid conversationId, MiniTurnInput? input, CancellationToken token) =>
        Safely(() => chat.TurnAsync(User, academyId, conversationId, input, token));
    [HttpGet("conversations/{conversationId:guid}/turns/{requestId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTurn(Guid academyId, Guid conversationId, Guid requestId, CancellationToken token) =>
        Safely(() => chat.ReadAsync(User, academyId, conversationId, requestId, token));
    [HttpGet("finance"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> FinanceAvailability(Guid academyId, [FromServices] PentaPaymentCollectionWorkflow collection,
        [FromServices] PentaInvoiceIssuanceWorkflow issuance, [FromServices] PentaInvoiceAdjustmentWorkflow adjustment,
        CancellationToken token) =>
        Safely(() => finance.ChatAvailabilityAsync(User, academyId, collection.Enabled, issuance.Enabled, adjustment.Enabled, token));

    [HttpPost("finance"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> FinanceTurn(Guid academyId, PentaFinanceChatInput? input, CancellationToken token) =>
        Safely(async () =>
        {
            var access = await finance.ChatAccessAsync(User, academyId, token);
            if (access != 204) return new(access);
            var request = PentaFinanceChat.Parse(input?.Text);
            if (request is not { } command)
                return new(422, Error: "Try finance overview, overdue invoices, recent expenses or recent payroll.");
            var result = await finance.ReadAsync(User, academyId, command.Kind, command.Invoice, token);
            return result.Value is { } value
                ? new(result.Status, PentaFinanceChat.Present(value))
                : new(result.Status);
        });

    private async Task<ActionResult> Safely(Func<Task<PentaConversationOutcome>> operation, bool mutation = false)
    {
        try { return Result(await operation()); }
        catch (Exception ex) when (ex is DbException or DbUpdateException or CryptographicException or InvalidOperationException)
        {
            // No SQL text, prompts, credentials or record values in failure logs.
            // A failed audit/store transaction must never become a success receipt.
            logger.LogWarning("PENTA store/read failed ({FailureType}); trace {TraceId}", ex.GetType().Name, HttpContext.TraceIdentifier);
            return StatusCode(503, new { message = mutation
                ? "PENTA could not verify or record this operation. Recover this same operation before retrying; a failed response does not confirm whether academy records were changed."
                : "PENTA could not verify or record this read. Do not repeat a pending request. Start a new conversation or use the manual workspace." });
        }
    }
    private ActionResult Result(PentaConversationOutcome result) => result.HttpStatus switch
    { 403 => Forbid(), 404 => NotFound(), _ => StatusCode(result.HttpStatus, result.Value ?? new { message = result.Error }) };
}
