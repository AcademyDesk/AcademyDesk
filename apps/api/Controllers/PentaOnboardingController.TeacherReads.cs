using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

public sealed partial class PentaOnboardingController
{
    private const string TeacherWorkspaceRoot = "~/api/teacher/penta/workspace";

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
