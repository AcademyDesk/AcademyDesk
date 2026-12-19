using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaChatController
{
    private const string TaskTeacherRoute = "tasks/conversations/{conversationId:guid}/teachers/{requestId:guid}";

    [HttpPost(TaskTeacherRoute + "/prepare"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> PrepareTaskTeacher(Guid academyId, Guid conversationId, Guid requestId, PentaTaskTeacherPreparation? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.PrepareTeacherAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpGet(TaskTeacherRoute), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> RecoverTaskTeacher(Guid academyId, Guid conversationId, Guid requestId,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ReadTeacherAsync(User, academyId, conversationId, requestId, token), mutation: true);

    [HttpPost(TaskTeacherRoute + "/approve"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ApproveTaskTeacher(Guid academyId, Guid conversationId, Guid requestId, PentaTaskTeacherDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ApproveTeacherAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskTeacherRoute + "/execute"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> ExecuteTaskTeacher(Guid academyId, Guid conversationId, Guid requestId, PentaTaskTeacherDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.ExecuteTeacherAsync(User, academyId, conversationId, requestId, input, token), mutation: true);

    [HttpPost(TaskTeacherRoute + "/cancel"), RequestSizeLimit(2048), Authorize(AuthenticationSchemes = "Identity.Bearer")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ActionResult> CancelTaskTeacher(Guid academyId, Guid conversationId, Guid requestId, PentaTaskTeacherDecision? input,
        [FromServices] PentaTaskConversations tasks, CancellationToken token) =>
        Safely(() => tasks.CancelTeacherAsync(User, academyId, conversationId, requestId, input, token), mutation: true);
}
