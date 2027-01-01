using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

namespace AcademyDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTeacherWorkspaceQuestionInput([property: JsonRequired] Guid RequestId, [property: JsonRequired] string Text);

public sealed partial class PentaOnboardingController
{
    private const string TeacherWorkspaceRoot = "~/api/teacher/penta/workspace";

    [HttpPost(TeacherWorkspaceRoot + "/interpret"), RequestSizeLimit(6 * 1024)]
    public Task<ActionResult> InterpretTeacherWorkspace(PentaTeacherWorkspaceQuestionInput input,
        [FromServices] PentaTeacherAttendanceQuestionWorkflow workflow, CancellationToken token) =>
        Safely(async () => {
            var result = await workflow.RouteWorkspaceAsync(User, input.RequestId, input.Text, token);
            return ToResult(result.Status, result.Value, result.Error);
        }, "Teacher workspace interpretation", workflow.WorkspaceEnabled);

    [HttpGet(TeacherWorkspaceRoot + "/classes/upcoming")]
    public Task<ActionResult> TeacherUpcomingClasses([FromServices] PentaTeacherAttendanceWorkflow workflow, CancellationToken token) =>
        Safely(async () => {
            var result = await workflow.UpcomingClassesAsync(User, token);
            return ToResult(result.Status, result.Value, result.Error);
        }, "assigned Teacher classes", workflow.ReadsEnabled);

    [HttpGet(TeacherWorkspaceRoot + "/classes/{sessionId:guid}/roster")]
    public Task<ActionResult> TeacherClassRoster(Guid sessionId, [FromQuery] string? q,
        [FromServices] PentaTeacherAttendanceWorkflow workflow, CancellationToken token) =>
        Safely(async () => {
            if (Request.Query.ContainsKey("q") && q is null) return BadRequest(new { message = "Enter 2 to 80 characters of a learner name." });
            var result = await workflow.ClassRosterAsync(User, sessionId, q, token);
            return ToResult(result.Status, result.Value, result.Error);
        }, "assigned Teacher roster", workflow.ReadsEnabled);
}
