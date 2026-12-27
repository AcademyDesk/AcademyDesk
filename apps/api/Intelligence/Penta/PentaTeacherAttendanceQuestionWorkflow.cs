using System.Security.Claims;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaAttendanceQuestionView(string Protocol,Guid RequestId,PentaAttendanceQuestionPlan Plan);
public sealed class PentaTeacherAttendanceQuestionWorkflow(TeacherAttendanceService attendance,PentaTeacherAttendanceWorkflow workflow,
    AcademyDeskDbContext db,IPentaAttendanceQuestionPlanner planner,IConfiguration config)
{
    public bool Enabled=>workflow.Enabled&&config.GetValue<bool>("Penta:TeacherAttendanceConversationEnabled");
    internal Task<TeacherAttendanceOutcome<object>> ReadinessAsync(ClaimsPrincipal user,CancellationToken token)=>
        !Enabled?Task.FromResult(new TeacherAttendanceOutcome<object>(404)):
        attendance.InTeacherScopeAsync<object>(user,async actor=>{
            await Audit(actor,"PentaTeacherAttendanceConversationReadiness",token);
            return new(200,new{protocol=PentaAttendanceQuestionContract.Version,requiresConfirmation=true});
        },token);
    internal async Task<TeacherAttendanceOutcome<PentaAttendanceQuestionView>> InterpretAsync(ClaimsPrincipal user,Guid request,string text,string? expected,CancellationToken token)
    {
        if(!Enabled)return new(404);
        if(request==Guid.Empty||string.IsNullOrWhiteSpace(text)||text.Length>1000||text.Any(c=>char.IsControl(c)&&c is not '\r' and not '\n' and not '\t')||
            !PentaAttendanceQuestionContract.Expected(expected))return new(400);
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
