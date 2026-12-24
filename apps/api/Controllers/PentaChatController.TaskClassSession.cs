using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    [HttpPost("tasks/conversations/{conversationId:guid}/class-sessions/{requestId:guid}/prepare"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskClassSession(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Prepare, PentaTaskCatalog.ClassCreate,
            User, academyId, conversationId, requestId, input, null, token), mutation: true);

    [HttpGet("tasks/conversations/{conversationId:guid}/class-sessions/{requestId:guid}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTaskClassSession(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Read, PentaTaskCatalog.ClassCreate,
            User, academyId, conversationId, requestId, null, null, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-sessions/{requestId:guid}/approve"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskClassSession(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Approve, PentaTaskCatalog.ClassCreate,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-sessions/{requestId:guid}/execute"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskClassSession(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Execute, PentaTaskCatalog.ClassCreate,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-sessions/{requestId:guid}/cancel"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskClassSession(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Cancel, PentaTaskCatalog.ClassCreate,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-reschedules/{requestId:guid}/prepare"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskClassReschedule(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Prepare, PentaTaskCatalog.ClassReschedule,
            User, academyId, conversationId, requestId, input, null, token), mutation: true);

    [HttpGet("tasks/conversations/{conversationId:guid}/class-reschedules/{requestId:guid}"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ReadTaskClassReschedule(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Read, PentaTaskCatalog.ClassReschedule,
            User, academyId, conversationId, requestId, null, null, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-reschedules/{requestId:guid}/approve"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskClassReschedule(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Approve, PentaTaskCatalog.ClassReschedule,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-reschedules/{requestId:guid}/execute"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskClassReschedule(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Execute, PentaTaskCatalog.ClassReschedule,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

    [HttpPost("tasks/conversations/{conversationId:guid}/class-reschedules/{requestId:guid}/cancel"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [RequestSizeLimit(2048)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskClassReschedule(Guid academyId, Guid conversationId, Guid requestId, PentaTaskClassDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ClassTaskAsync(PentaTaskConversations.ClassTaskAction.Cancel, PentaTaskCatalog.ClassReschedule,
            User, academyId, conversationId, requestId, null, input, token), mutation: true);

}
