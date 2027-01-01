using System.Security.Claims;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaAttendanceQuestionView(string Protocol,Guid RequestId,PentaAttendanceQuestionPlan Plan);
public sealed record PentaTeacherWorkspaceIntentView(string Protocol, Guid RequestId, PentaTeacherWorkspaceIntent Intent);
public sealed class PentaTeacherAttendanceQuestionWorkflow(TeacherAttendanceService attendance,PentaTeacherAttendanceWorkflow workflow,
    AcademyDeskDbContext db,IPentaAttendanceQuestionPlanner planner,IConfiguration config)
{
    public bool Enabled=>workflow.Enabled&&config.GetValue<bool>("Penta:TeacherAttendanceConversationEnabled");
    public bool WorkspaceEnabled => Enabled && workflow.ReadsEnabled;

    internal async Task<TeacherAttendanceOutcome<PentaTeacherWorkspaceIntentView>> RouteWorkspaceAsync(
        ClaimsPrincipal user, Guid request, string? text, CancellationToken token)
    {
        if (!WorkspaceEnabled) return new(404);
        if (!ValidQuestion(request, text)) return new(400);
        var before = await attendance.InTeacherScopeAsync<TeacherAttendanceActor>(user, async actor => {
            await Audit(actor, "PentaTeacherWorkspaceQuestionRequested", token);
            return new(200, actor);
        }, token);
        if (before.Value is null) return new(before.Status, Error: before.Error);

        var intent = await planner.RouteWorkspaceAsync(request, text!, token);
        return await attendance.InTeacherScopeAsync<PentaTeacherWorkspaceIntentView>(user, async actor => {
            if (actor != before.Value) return new(403);
            if (intent?.IsValid(text!) != true) return new(503, Error: "PENTA could not verify the request. Manual Attendance remains available.");
            await Audit(actor, "PentaTeacherWorkspaceQuestionInterpreted", token);
            return new(200, new(PentaTeacherWorkspaceIntent.Protocol, request, intent));
        }, token);
    }

    private static bool ValidQuestion(Guid request, string? text) => request != Guid.Empty && !string.IsNullOrWhiteSpace(text) &&
        text.Length <= 1000 && !text.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t');
    internal Task<TeacherAttendanceOutcome<object>> ReadinessAsync(ClaimsPrincipal user,CancellationToken token)=>
        !Enabled?Task.FromResult(new TeacherAttendanceOutcome<object>(404)):
        attendance.InTeacherScopeAsync<object>(user,async actor=>{
            await Audit(actor,"PentaTeacherAttendanceConversationReadiness",token);
            object readiness = WorkspaceEnabled
                ? new { protocol = PentaAttendanceQuestionContract.Version, requiresConfirmation = true, workspaceProtocol = PentaTeacherWorkspaceIntent.Protocol }
                : new { protocol = PentaAttendanceQuestionContract.Version, requiresConfirmation = true };
            return new(200, readiness);
        },token);
    internal async Task<TeacherAttendanceOutcome<PentaAttendanceQuestionView>> InterpretAsync(ClaimsPrincipal user,Guid request,string text,string? expected,CancellationToken token)
    {
        if(!Enabled)return new(404);
        if (!ValidQuestion(request, text) || !PentaAttendanceQuestionContract.Expected(expected)) return new(400);
        var before=await attendance.InTeacherScopeAsync<TeacherAttendanceActor>(user,async actor=>{
            await Audit(actor,"PentaTeacherAttendanceQuestionRequested",token);return new(200,actor);
        },token);
        if(before.Value is null)return new(before.Status,Error:before.Error);
        // Existing scope transaction is disposed before private model I/O.
        var result=await planner.InterpretAsync(request,text,expected,token);
        return await attendance.InTeacherScopeAsync<PentaAttendanceQuestionView>(user,async actor=>{
            if(actor!=before.Value)return new(403);
            if(!PentaAttendanceQuestionContract.Valid(result.Plan,text))return new(503,Error:"PENTA could not verify those attendance details. No mark was prepared. Manual Attendance remains available.");
            await Audit(actor,"PentaTeacherAttendanceQuestionInterpreted",token);
            return new(200,new(PentaAttendanceQuestionContract.Version,request,result.Plan!));
        },token);
    }
    private async Task Audit(TeacherAttendanceActor actor,string action,CancellationToken token)
    {
        db.AuditLogs.Add(new AuditLog{AcademyId=actor.AcademyId,ActorUserId=actor.UserId,EntityId=actor.TeacherId,
            EntityType="Teacher",Action=action,OccurredAtUtc=DateTime.UtcNow});await db.SaveChangesAsync(token);
    }
}
