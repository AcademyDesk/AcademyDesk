using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-updates/{requestId:guid}/prepare"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskEnrollmentUpdate(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Prepare, PentaEnrollmentFields.UpdateTool,
            User, academyId, conversationId, requestId, input, null, token), mutation: true);

    [HttpGet("tasks/conversations/{conversationId:guid}/enrollment-updates/{requestId:guid}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTaskEnrollmentUpdate(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Read, PentaEnrollmentFields.UpdateTool,
            User, academyId, conversationId, requestId, null, null, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-updates/{requestId:guid}/approve"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskEnrollmentUpdate(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Approve, PentaEnrollmentFields.UpdateTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-updates/{requestId:guid}/execute"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskEnrollmentUpdate(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Execute, PentaEnrollmentFields.UpdateTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-updates/{requestId:guid}/cancel"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskEnrollmentUpdate(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Cancel, PentaEnrollmentFields.UpdateTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-transfers/{requestId:guid}/prepare"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskEnrollmentTransfer(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Prepare, PentaEnrollmentFields.TransferTool,
            User, academyId, conversationId, requestId, input, null, token), mutation: true);

    [HttpGet("tasks/conversations/{conversationId:guid}/enrollment-transfers/{requestId:guid}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTaskEnrollmentTransfer(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Read, PentaEnrollmentFields.TransferTool,
            User, academyId, conversationId, requestId, null, null, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-transfers/{requestId:guid}/approve"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskEnrollmentTransfer(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Approve, PentaEnrollmentFields.TransferTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-transfers/{requestId:guid}/execute"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskEnrollmentTransfer(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Execute, PentaEnrollmentFields.TransferTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/enrollment-transfers/{requestId:guid}/cancel"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskEnrollmentTransfer(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.EnrollmentLifecycleTaskAsync(PentaTaskConversations.EnrollmentLifecycleTaskAction.Cancel, PentaEnrollmentFields.TransferTool,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

}
