using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.DataProtection;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // A scripted planner isolates real host authority/audit/SQL behaviour; it is not model-quality evidence.
    private sealed class AttendanceQuestionProbeState
    {
        internal int Calls;
        internal PentaAttendanceQuestionPlan? Plan=new("details","Browser Attendance Piano","Mira Attendance Test","was not here",null,null,null);
        internal Func<Task>? During;
    }
    private sealed class AttendanceQuestionProbe(AttendanceQuestionProbeState state,AcademyDeskDbContext db,IdentityDbContext identity):IPentaAttendanceQuestionPlanner
    {
        public async Task<PentaAttendanceQuestionOutcome> InterpretAsync(Guid request,string text,string? expected,CancellationToken token)
        {
            PentaRequire(db.Database.CurrentTransaction is null&&identity.Database.CurrentTransaction is null,"A SQL transaction spans inference.");
            state.Calls++;if(state.During is not null)await state.During();return new(state.Plan);
        }
    }
    private static async Task VerifyAttendanceQuestionsAsync(QaApiFactory original,HttpClient baseClient,QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> work){using var scope=original.Services.CreateScope();return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());}
        async Task Identity(Func<IdentityDbContext,Task> work){using var scope=original.Services.CreateScope();await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());}
        var academy=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy A").Select(x=>x.Id).SingleAsync());
        var foreign=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy B").Select(x=>x.Id).SingleAsync());
        var f=await SeedBrowserTeacherAttendanceAsync(original,academy);
        var state=new AttendanceQuestionProbeState();var checks=0;
        var flags=new Dictionary<string,string?>{["Penta:Enabled"]="true",["Penta:TeacherAttendanceEnabled"]="true",["Penta:TeacherAttendanceConversationEnabled"]="true"};
        using var host=new QaApiFactory(manifest,flags).WithWebHostBuilder(b=>b.ConfigureTestServices(s=>s.AddScoped<IPentaAttendanceQuestionPlanner>(p=>new AttendanceQuestionProbe(state,p.GetRequiredService<AcademyDeskDbContext>(),p.GetRequiredService<IdentityDbContext>()))));
        using var client=host.CreateClient();
        var teacher=await LoginAsync(baseClient,AttendanceBrowserEmail,"Synthetic!39Ab");
        var admin=await LoginAsync(baseClient,"qa-admin-a@example.invalid","Synthetic!39Ab");
        await CreateAccessActorAsync(original,"qa-attendance-student@example.invalid","Student",academy);
        var student=await LoginAsync(baseClient,"qa-attendance-student@example.invalid","Synthetic!39Ab");
        const string root="/api/teacher/penta/attendance",text="Mira Attendance Test was not here in Browser Attendance Piano.";
        object Input(string t=text)=>new PentaAttendanceQuestionInput(Guid.NewGuid(),t);
        void Pass(string name){checks++;Console.WriteLine("PASS: ATTENDANCEQUESTION "+name);}
        async Task<HttpResponseMessage> Send(HttpClient target,string? bearer,string path,object? body=null,HttpMethod? method=null){
            using var request=new HttpRequestMessage(method??(body is null?HttpMethod.Get:HttpMethod.Post),root+path);
            if(bearer is not null)request.Headers.Authorization=new("Bearer",bearer);
            if(body is not null)request.Content=JsonContent.Create(body,options:new JsonSerializerOptions());return await target.SendAsync(request);
        }
        async Task Status(string name,string? bearer,string path,object? body,HttpStatusCode expected,bool noModel=false,HttpClient? target=null){
            var before=state.Calls;using var reply=await Send(target??client,bearer,path,body);RequireFinanceStatus(reply,expected,name);
            if(noModel)PentaRequire(before==state.Calls,"Denied request reached model.");Pass(name);
        }
        async Task<string> Data()=>await Db(async db=>JsonSerializer.Serialize(new{
            marks=await db.AttendanceRecords.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),notices=await db.Notifications.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            drafts=await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        var initial=await Data();
        await Status("anonymous denied",null,"/interpret",Input(),HttpStatusCode.Unauthorized,true);
        await Status("admin cannot borrow Teacher authority",admin,"/interpret",Input(),HttpStatusCode.Forbidden,true);
        await Status("student cannot borrow Teacher authority",student,"/interpret",Input(),HttpStatusCode.Forbidden,true);
        await Status("readiness confirms explicit review",teacher,"/conversation-readiness",null,HttpStatusCode.OK,true);
        await Status("authority injection denied",teacher,"/interpret",new{requestId=Guid.NewGuid(),text,role="Owner"},HttpStatusCode.BadRequest,true);
        await Status("empty request denied",teacher,"/interpret",new{requestId=Guid.Empty,text},HttpStatusCode.BadRequest,true);
        await Status("invalid expected field denied",teacher,"/interpret",new{requestId=Guid.NewGuid(),text,expectedField="approve"},HttpStatusCode.BadRequest,true);
        await Status("unbounded text denied",teacher,"/interpret",Input(new string('x',1001)),HttpStatusCode.BadRequest,true);
        using(var r=await Send(client,teacher,"/interpret",Input())){
            RequireFinanceStatus(r,HttpStatusCode.OK,"literal interpretation");var view=await r.Content.ReadFromJsonAsync<PentaAttendanceQuestionView>();
            PentaRequire(view is not null&&view.Plan==state.Plan&&view.Protocol==PentaAttendanceQuestionContract.Version,"Interpretation differs.");Pass("literal one-mark intake without SQL transaction during I/O");
        }
        PentaRequire(initial==await Data(),"Interpretation changed domain state.");Pass("interpretation creates no mark notice draft or ledger mutation");
        var good=state.Plan;
        state.Plan=good! with{StatusQuote="here"};await Status("negated status cannot become Present",teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        state.Plan=good;await Status("explicit optional note cannot be dropped",teacher,"/interpret",Input(text+" Note: Train delay."),HttpStatusCode.ServiceUnavailable);
        state.Plan=good;await Status("explicit note removal cannot be dropped",teacher,"/interpret",Input(text+" No note"),HttpStatusCode.ServiceUnavailable);
        state.Plan=good! with{StatusQuote=null};await Status("explicit mark cannot reuse a previous mark",teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        state.Plan=good! with{LearnerName="Invented"};await Status("invented learner rejected",teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        state.Plan=new("clarify",null,null,null,null,null,null);await Status("clarification retains no proposed write",teacher,"/interpret",Input("Which one?"),HttpStatusCode.OK);
        state.Plan=new("unavailable",null,null,null,null,null,null);await Status("unsupported request has no partial write",teacher,"/interpret",Input("Mark everyone present and email them"),HttpStatusCode.OK);
        state.Plan=null;await Status("provider down withholds interpretation",teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        state.Plan=good;
        foreach(var change in new[]{"inactive","stamp","tenant","profile","membership","teacher-inactive","academy-inactive"}){
            Guid? roleId=null;string? stamp=null;
            state.During=async()=>{
                if(change is "teacher-inactive" or "academy-inactive"){
                    await Db(async db=>{if(change=="teacher-inactive")(await db.Teachers.SingleAsync(x=>x.Id==f.Teacher)).IsActive=false;else(await db.Academies.SingleAsync(x=>x.Id==academy)).IsActive=false;return await db.SaveChangesAsync();});return;
                }
                await Identity(async db=>{var user=await db.Users.SingleAsync(x=>x.Id==f.Actor);stamp=user.SecurityStamp;
                    switch(change){case "inactive":user.IsActive=false;break;case "stamp":user.SecurityStamp=Guid.NewGuid().ToString();break;case "tenant":user.AcademyId=foreign;break;case "profile":user.TeacherId=null;break;
                        case "membership":var member=await db.UserRoles.SingleAsync(x=>x.UserId==user.Id);roleId=member.RoleId;db.UserRoles.Remove(member);break;}await db.SaveChangesAsync();});
            };
            await Status("authority rechecked after model "+change,teacher,"/interpret",Input(),HttpStatusCode.Forbidden);state.During=null;
            await Identity(async db=>{var user=await db.Users.SingleAsync(x=>x.Id==f.Actor);user.IsActive=true;user.AcademyId=academy;user.TeacherId=f.Teacher;if(stamp is not null)user.SecurityStamp=stamp;
                if(roleId is {} role)db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>{UserId=user.Id,RoleId=role});await db.SaveChangesAsync();});
            await Db(async db=>{(await db.Teachers.SingleAsync(x=>x.Id==f.Teacher)).IsActive=true;(await db.Academies.SingleAsync(x=>x.Id==academy)).IsActive=true;return await db.SaveChangesAsync();});
        }
        foreach(var action in new[]{"PentaTeacherAttendanceQuestionRequested","PentaTeacherAttendanceQuestionInterpreted"}){
            using var faultHost=new QaApiFactory(manifest,flags,isolatedDomainInterceptor:new EnrollmentSharedAuditFault(action)).WithWebHostBuilder(b=>b.ConfigureTestServices(s=>s.AddScoped<IPentaAttendanceQuestionPlanner>(p=>new AttendanceQuestionProbe(state,p.GetRequiredService<AcademyDeskDbContext>(),p.GetRequiredService<IdentityDbContext>()))));
            using var faultClient=faultHost.CreateClient();var before=await Db(db=>db.AuditLogs.CountAsync(x=>x.Action==action));
            await Status("mandatory audit blocks "+action,teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable,action.EndsWith("Requested"),faultClient);
            PentaRequire(before==await Db(db=>db.AuditLogs.CountAsync(x=>x.Action==action)),"Failed audit committed.");
        }
        using(var disabled=new QaApiFactory(manifest,new Dictionary<string,string?>{["Penta:Enabled"]="true",["Penta:TeacherAttendanceEnabled"]="true"}))
        using(var disabledClient=disabled.CreateClient())await Status("conversation default off",teacher,"/interpret",Input(),HttpStatusCode.NotFound,true,disabledClient);
        PentaRequire(initial==await Data(),"Interpretation/failure changed attendance or ledger.");Pass("all intake faults preserve domain rows");
        // Resolve only real assigned class/current active enrollment; then reuse the existing protected review/confirmation.
        using(var optionsHost=new QaApiFactory(manifest,flags))await VerifyTeacherAttendanceBrowserOptionsAsync(optionsHost,academy,f);Pass("current assigned class and active roster resolution");
        var path=$"/sessions/{f.Session}/drafts/{Guid.NewGuid()}";
        var payload=new{payload=new{tool_key="AcademyDesk.TeacherAttendance.Mark",tool_revision=1,fields=new{
            StudentId=new{kind="reference",value=f.Learner.ToString("D")},Status=new{kind="text",value="Absent"},Notes=new{kind="text",value="Browser attendance note"}}}};
        using var prep=await Send(client,teacher,path,payload,HttpMethod.Put);RequireFinanceStatus(prep,HttpStatusCode.Created,"review preparation");
        var draft=(await prep.Content.ReadFromJsonAsync<PentaTeacherAttendanceDraft>())!;
        PentaRequire(draft.Labels==new PentaTeacherAttendanceLabels("Browser Attendance Piano","Mira Attendance Test")&&draft.Status=="Prepared","Readable review labels missing.");
        PentaRequire(!await Db(db=>db.AttendanceRecords.AnyAsync(x=>x.ClassSessionId==f.Session)),"Review saved attendance.");Pass("readable protected review does not save mark");
        await Db(async db=>{(await db.Students.SingleAsync(x=>x.Id==f.Learner)).FirstName="Changed";return await db.SaveChangesAsync();});
        using(var renamed=await Send(client,teacher,path)){
            RequireFinanceStatus(renamed,HttpStatusCode.OK,"frozen labels");var recovered=(await renamed.Content.ReadFromJsonAsync<PentaTeacherAttendanceDraft>())!;
            PentaRequire(recovered.Labels==draft.Labels,"New protected review labels changed with live name.");Pass("new protected review freezes its readable labels");
        }
        await Db(async db=>{(await db.Students.SingleAsync(x=>x.Id==f.Learner)).FirstName="Mira";return await db.SaveChangesAsync();});
        await Db(async db=>{var row=await db.PentaOnboardingDrafts.SingleAsync(x=>x.ActorUserId==f.Actor);
            var protector=host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("academy.assigned-teacher-attendance.v1",row.Id.ToString("D"),row.AcademyId.ToString("D"),row.ActorUserId.ToString("D"),row.SessionId.ToString("D"),FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.CreatedAtUtc.Ticks}:{row.ExpiresAtUtc.Ticks}"));
            var json=JsonNode.Parse(protector.Unprotect(row.ProtectedBody))!.AsObject();json.Remove("Labels");row.ProtectedBody=protector.Protect(json.ToJsonString());return await db.SaveChangesAsync();});
        using(var legacy=await Send(client,teacher,path)){
            RequireFinanceStatus(legacy,HttpStatusCode.OK,"legacy protected draft");var recovered=(await legacy.Content.ReadFromJsonAsync<PentaTeacherAttendanceDraft>())!;
            PentaRequire(recovered.Labels==draft.Labels&&recovered.PayloadHash==draft.PayloadHash,"Legacy labels/digest differs.");Pass("legacy protected body gains authorized readable labels without digest change");
        }
        using(var refused=await Send(client,teacher,path+"/confirm",new{payloadHash=draft.PayloadHash,intent="send"}))RequireFinanceStatus(refused,HttpStatusCode.BadRequest,"wrong approval");Pass("explicit approval intent required");
        var confirm=new{payloadHash=draft.PayloadHash,intent="ConfirmTeacherAttendanceAndQueueInApp"};
        using(var committed=await Send(client,teacher,path+"/confirm",confirm))RequireFinanceStatus(committed,HttpStatusCode.Created,"one confirmed mark");Pass("existing confirmed attendance transaction");
        using(var recovery=await Send(client,teacher,path)){
            RequireFinanceStatus(recovery,HttpStatusCode.OK,"GET only recovery");var receipt=(await recovery.Content.ReadFromJsonAsync<PentaTeacherAttendanceDraft>())!;
            PentaRequire(receipt.Status=="Succeeded"&&receipt.Labels==draft.Labels&&receipt.Receipt?.InAppQueued==1,"Recovered outcome differs.");Pass("discarded confirmation GET recovers exact labelled receipt");
        }
        using(var replay=await Send(client,teacher,path+"/confirm",confirm))RequireFinanceStatus(replay,HttpStatusCode.OK,"idempotent confirmation");Pass("same confirmation cannot duplicate");
        await VerifyBrowserTeacherAttendanceAsync(original,academy,f);Pass("exactly one mark one notice one audit");
        state.Plan=null;await Status("AI down does not disable Manual route",teacher,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        {using var request=new HttpRequestMessage(HttpMethod.Get,$"/api/teacher/sessions/{f.Session}/attendance");request.Headers.Authorization=new("Bearer",teacher);
            using var response=await client.SendAsync(request);RequireFinanceStatus(response,HttpStatusCode.OK,"Manual attendance read");Pass("Manual attendance remains usable");}
        PentaRequire(checks==40,"Attendance question native case count changed.");
        Console.WriteLine($"PASS: ATTENDANCEQUESTION REGRESSION {checks} passed; real Identity disposable SQL; scripted interpretation only.");
        await VerifyTeacherWorkspaceReadsAsync(original,baseClient,manifest,academy,foreign,f);
    }
}
