using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    private const string TaskStudentRoute = "tasks/conversations/{conversationId:guid}/students/{requestId:guid}";

    [HttpPost(TaskStudentRoute + "/prepare"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskStudent(Guid academyId, Guid conversationId, Guid requestId, PentaTaskStudentPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PrepareStudentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpGet(TaskStudentRoute), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> RecoverTaskStudent(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ReadStudentAsync(User, academyId, conversationId, requestId, token), mutation: true);

    [HttpPost(TaskStudentRoute + "/approve"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskStudent(Guid academyId, Guid conversationId, Guid requestId, PentaTaskStudentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ApproveStudentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskStudentRoute + "/execute"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskStudent(Guid academyId, Guid conversationId, Guid requestId, PentaTaskStudentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ExecuteStudentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskStudentRoute + "/cancel"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskStudent(Guid academyId, Guid conversationId, Guid requestId, PentaTaskStudentDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.CancelStudentAsync(User, academyId, conversationId, requestId, input, token), mutation: true);
}
