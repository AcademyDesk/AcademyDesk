using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    private const string TaskBatchRoute = "tasks/conversations/{conversationId:guid}/batches/{requestId:guid}";

    [HttpPost(TaskBatchRoute + "/prepare"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskBatch(Guid academyId, Guid conversationId, Guid requestId, PentaBatchPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PrepareBatchAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpGet(TaskBatchRoute), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> RecoverTaskBatch(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ReadBatchAsync(User, academyId, conversationId, requestId, token), mutation: true);

    [HttpPost(TaskBatchRoute + "/approve"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskBatch(Guid academyId, Guid conversationId, Guid requestId, PentaBatchDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ApproveBatchAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskBatchRoute + "/execute"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskBatch(Guid academyId, Guid conversationId, Guid requestId, PentaBatchDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ExecuteBatchAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskBatchRoute + "/cancel"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskBatch(Guid academyId, Guid conversationId, Guid requestId, PentaBatchDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.CancelBatchAsync(User, academyId, conversationId, requestId, input, token), mutation: true);
}
