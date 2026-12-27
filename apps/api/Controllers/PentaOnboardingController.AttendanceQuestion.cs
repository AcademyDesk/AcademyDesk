using System.Text.Json.Serialization;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Mvc;

namespace AcademyDesk.Api.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaAttendanceQuestionInput([property:JsonRequired]Guid RequestId,[property:JsonRequired]string Text,string? ExpectedField=null);
public sealed partial class PentaOnboardingController
{
    [HttpGet(TeacherAttendanceRoot+"/conversation-readiness")]
    public Task<ActionResult> AttendanceConversationReadiness([FromServices]PentaTeacherAttendanceQuestionWorkflow workflow,CancellationToken token)=>
        Safely(async()=>{var r=await workflow.ReadinessAsync(User,token);return ToResult(r.Status,r.Value,r.Error);},"attendance interpretation",workflow.Enabled);
    [HttpPost(TeacherAttendanceRoot+"/interpret"),RequestSizeLimit(6*1024)]
    public Task<ActionResult> InterpretAttendanceQuestion(PentaAttendanceQuestionInput input,[FromServices]PentaTeacherAttendanceQuestionWorkflow workflow,CancellationToken token)=>
        Safely(async()=>{var r=await workflow.InterpretAsync(User,input.RequestId,input.Text,input.ExpectedField,token);return ToResult(r.Status,r.Value,r.Error);},"attendance interpretation",workflow.Enabled);
}
