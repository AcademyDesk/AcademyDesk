using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    private const string TaskEnrollmentRoute = "tasks/conversations/{conversationId:guid}/enrollments/{requestId:guid}";

    [HttpPost(TaskEnrollmentRoute + "/prepare"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskEnrollment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PrepareEnrollmentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpGet(TaskEnrollmentRoute), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> RecoverTaskEnrollment(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ReadEnrollmentAsync(User, academyId, conversationId, requestId, token), mutation: true);

    [HttpPost(TaskEnrollmentRoute + "/approve"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskEnrollment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ApproveEnrollmentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskEnrollmentRoute + "/execute"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskEnrollment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ExecuteEnrollmentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskEnrollmentRoute + "/cancel"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskEnrollment(Guid academyId, Guid conversationId, Guid requestId, PentaTaskEnrollmentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.CancelEnrollmentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);
}
