using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    [HttpPost("tasks/conversations/{conversationId:guid}/payments/{requestId:guid}/prepare"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskPayment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskPaymentPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PaymentTaskAsync(PentaTaskConversations.PaymentTaskAction.Prepare, PentaPaymentFields.Tool,
            User, academyId, conversationId, requestId, input, null, token), mutation: true);

    [HttpGet("tasks/conversations/{conversationId:guid}/payments/{requestId:guid}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTaskPayment(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PaymentTaskAsync(PentaTaskConversations.PaymentTaskAction.Read, PentaPaymentFields.Tool,
            User, academyId, conversationId, requestId, null, null, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/payments/{requestId:guid}/approve"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskPayment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskPaymentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PaymentTaskAsync(PentaTaskConversations.PaymentTaskAction.Approve, PentaPaymentFields.Tool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/payments/{requestId:guid}/execute"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskPayment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskPaymentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PaymentTaskAsync(PentaTaskConversations.PaymentTaskAction.Execute, PentaPaymentFields.Tool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/payments/{requestId:guid}/cancel"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskPayment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskPaymentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PaymentTaskAsync(PentaTaskConversations.PaymentTaskAction.Cancel, PentaPaymentFields.Tool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

}
