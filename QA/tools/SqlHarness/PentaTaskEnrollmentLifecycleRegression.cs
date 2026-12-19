using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Security;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Explicit synthetic planner: proves protected host/SQL integrity, not LLM quality.
    private sealed class LifecycleTaskQaPlanner : IPentaTaskPlanner
    {
        internal Guid Source, Target; internal string Tool = PentaEnrollmentFields.UpdateTool, Status = "Paused", Kind = "create";
        internal string? Reason = "Summer break"; internal int Calls;
        public Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            Calls++;
            object F(string kind, object value) => new { kind, value };
            var fields = new Dictionary<string, object> { ["EnrollmentId"] = F("reference", Source.ToString("D")) };
            if (Tool == PentaEnrollmentFields.UpdateTool) { fields["Status"] = F("text", Status); if (Reason is not null) fields["LifecycleReason"] = F("text", Reason); }
            else { fields["TargetBatchId"] = F("reference", Target.ToString("D")); fields["TransferDate"] = F("date", "2026-12-20"); }
            object? plan = Kind == "create" ? new { contract = PentaTaskPlanning.Contract, base_revision = 0,
                steps = new[] { new { id = "change", tool_key = Tool, tool_revision = 1, fields,
                    bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() } } } : null;
            return Task.FromResult(new PentaTaskPlannerOutcome(JsonSerializer.SerializeToElement(new {
                contract = PentaTaskDialogue.Contract, request_ref = request.GetProperty("request_ref").GetString(), kind = Kind, plan, edits = Array.Empty<object>() })));
        }
    }
    private sealed record LifecycleTaskCase(string Conversation, string Operation, string Tool, Enrollment Source, Batch Target);
    private static async Task VerifyPentaTaskEnrollmentLifecycleAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> work) { using var scope=original.Services.CreateScope();return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task Auth(Func<IdentityDbContext, Task> work) { using var scope=original.Services.CreateScope();await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>()); }
        var academy=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy A").Select(x=>x.Id).SingleAsync());
        var foreign=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy B").Select(x=>x.Id).SingleAsync());
        var course=await Db(db=>db.Courses.Where(x=>x.AcademyId==academy).Select(x=>x.Id).SingleAsync());
        var student=await Db(db=>db.Students.Where(x=>x.AcademyId==academy).Select(x=>x.Id).SingleAsync());
        var foreignStudent=await Db(db=>db.Students.Where(x=>x.AcademyId==foreign).Select(x=>x.Id).SingleAsync());
        var actor=await CreateAccessActorAsync(original,"qa-task-life@example.invalid","AcademyAdmin",academy);
        await CreateAccessActorAsync(original,"qa-task-life-other@example.invalid","AcademyAdmin",academy);
        var bearer=await LoginAsync(baseClient,"qa-task-life@example.invalid","Synthetic!39Ab");
        var other=await LoginAsync(baseClient,"qa-task-life-other@example.invalid","Synthetic!39Ab");
        var teacher=await LoginAsync(baseClient,"qa-teacher-a@example.invalid","Synthetic!39Ab");
        var foreignBearer=await LoginAsync(baseClient,"qa-admin-b@example.invalid","Synthetic!39Ab");
        var flags=new Dictionary<string,string?> { ["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Tasks:BatchCreationEnabled"]="true",
            ["Penta:Tasks:ResultCoordinationEnabled"]="true",["Penta:Tasks:EnrollmentLifecycleEnabled"]="true" };
        var planner=new LifecycleTaskQaPlanner();var clock=new BatchTaskQaClock();
        using var factory=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock);using var client=factory.CreateClient();
        var root=$"/api/academies/{academy}/penta/chat/tasks/conversations";var checks=0;
        void Pass(string label) {checks++;Console.WriteLine("PASS: TASKLIFE "+label);}
        async Task<HttpResponseMessage> Send(string method,string path,object? body=null,string? auth=null,bool anonymous=false,HttpClient? host=null) {
            using var request=new HttpRequestMessage(new HttpMethod(method),path);if(!anonymous)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",auth??bearer);
            if(body is not null)request.Content=JsonContent.Create(body);return await(host??client).SendAsync(request); }
        async Task<T> Value<T>(string method,string path,object? body,HttpStatusCode status) {using var response=await Send(method,path,body);RequireFinanceStatus(response,status,"task lifecycle "+method);return(await response.Content.ReadFromJsonAsync<T>())!;}
        async Task<string> Snapshot()=>await Db(async db=>JsonSerializer.Serialize(new {enrollments=await db.Enrollments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            drafts=await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),sessions=await db.PentaMiniSessions.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            turns=await db.PentaMiniTurns.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),audits=await db.AuditLogs.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new {invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        PentaRequire(typeof(PentaTaskConversations).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is null, "Source-only API required.");
        await Db(async db=>{var invoice=new Invoice{AcademyId=academy,StudentId=student,InvoiceNumber="QA-LIFE-LEDGER",TotalAmount=1000m,Currency="INR"};db.AddRange(invoice,new Payment{AcademyId=academy,InvoiceId=invoice.Id,Amount=600m,Currency="INR",Status="Reconciled"});await db.SaveChangesAsync();return true;});
        var money=await Money();
        async Task Refuse(string label,string method,string path,object? body,HttpStatusCode status,string? auth=null,bool anonymous=false,HttpClient? host=null) {
            var before=await Snapshot();var calls=planner.Calls;using var reply=await Send(method,path,body,auth,anonymous,host);RequireFinanceStatus(reply,status,label);
            PentaRequire(before==await Snapshot()&&planner.Calls==calls,"Refused lifecycle action changed state or called the planner.");Pass(label); }
        async Task<(Enrollment Source,Batch Target)> Source(string label,int capacity=3) => await Db(async db=>{
            var sourceBatch=new Batch {AcademyId=academy,CourseId=course,Name="Life source "+label,Capacity=30,WaitlistCapacity=2};
            var target=new Batch {AcademyId=academy,CourseId=course,Name="Life target "+label,Capacity=capacity,WaitlistCapacity=2};
            var enrollment=new Enrollment {AcademyId=academy,StudentId=student,BatchId=sourceBatch.Id,Status="Active",StartDate=new(2026,12,1)};
            db.AddRange(sourceBatch,target,enrollment);await db.SaveChangesAsync();return(enrollment,target); });
        async Task<LifecycleTaskCase> Draft(string label,bool transfer=false,(Enrollment Source,Batch Target)? supplied=null) {
            var data=supplied??await Source(label);planner.Source=data.Source.Id;planner.Target=data.Target.Id;planner.Tool=transfer?PentaEnrollmentFields.TransferTool:PentaEnrollmentFields.UpdateTool;planner.Kind="create";
            var session=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);var conversation=root+"/"+session.ConversationId;
            var turn=await Value<PentaTaskTurnReceipt>("POST",conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,"Apply the synthetic enrollment lifecycle request."),HttpStatusCode.Created);
            PentaRequire(turn.Kind=="DRAFT","Synthetic lifecycle planner did not produce a valid draft.");
            return new(conversation,conversation+"/enrollment-"+(transfer?"transfers":"updates")+"/"+Guid.NewGuid(),planner.Tool,data.Source,data.Target); }
        static PentaTaskEnrollmentPreparation Preparation()=>new(1,"change");
        static PentaTaskEnrollmentDecision Decision(PentaTaskEnrollmentLifecycleView view,bool approve=false)=>new(view.Revision,view.PayloadHash,view.ApprovalId,
            approve?(view.Change.Tool==PentaEnrollmentFields.UpdateTool?PentaEnrollmentCreationWorkflow.UpdateIntent:PentaEnrollmentCreationWorkflow.TransferIntent):null);
        async Task<PentaTaskEnrollmentLifecycleView> Prepare(LifecycleTaskCase item)=>await Value<PentaTaskEnrollmentLifecycleView>("POST",item.Operation+"/prepare",Preparation(),HttpStatusCode.Created);
        async Task<PentaTaskEnrollmentLifecycleView> Approve(LifecycleTaskCase item,PentaTaskEnrollmentLifecycleView view)=>await Value<PentaTaskEnrollmentLifecycleView>("POST",item.Operation+"/approve",Decision(view,true),HttpStatusCode.OK);
        async Task Fault(string action,string label,string method,string path,object? body) {
            var fault=new EnrollmentSharedAuditFault(action);using var bad=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock,isolatedDomainInterceptor:fault);using var http=bad.CreateClient();
            await Refuse(label,method,path,body,HttpStatusCode.ServiceUnavailable,host:http);PentaRequire(fault.Hits==1,"Required lifecycle audit fault was not reached."); }
        var main=await Draft("update");
        var offFlags=new Dictionary<string,string?>(flags){["Penta:Tasks:EnrollmentLifecycleEnabled"]="false"};
        using(var off=new QaApiFactory(manifest,offFlags,isolatedTaskPlanner:planner))using(var http=off.CreateClient())await Refuse("disabled adapter404", "POST",main.Operation+"/prepare",Preparation(),HttpStatusCode.NotFound,host:http);
        await Refuse("anonymous401","POST",main.Operation+"/prepare",Preparation(),HttpStatusCode.Unauthorized,anonymous:true);
        await Refuse("teacher403","POST",main.Operation+"/prepare",Preparation(),HttpStatusCode.Forbidden,auth:teacher);
        await Refuse("foreign tenant403","POST",main.Operation+"/prepare",Preparation(),HttpStatusCode.Forbidden,auth:foreignBearer);
        await Refuse("other actor404","POST",main.Operation+"/prepare",Preparation(),HttpStatusCode.NotFound,auth:other);
        await Refuse("browser payload and role injection400","POST",main.Operation+"/prepare",new{expectedVersion=1,stepId="change",role="Owner",payload="untrusted"},HttpStatusCode.BadRequest);
        await Fault("PentaTaskEnrollmentLifecyclePrepared","prepare audit rollback","POST",main.Operation+"/prepare",Preparation());
        var prepared=await Prepare(main);PentaRequire(prepared.Change.EnrollmentId==main.Source.Id&&prepared.Labels.Student.Contains("Isolated-A"),"Scoped review references are wrong.");Pass("exact existing enrollment and labels prepared");
        await Refuse("unapproved execution409","POST",main.Operation+"/execute",Decision(prepared),HttpStatusCode.Conflict);
        await Refuse("wrong intent409","POST",main.Operation+"/approve",Decision(prepared,true) with{Intent="ApproveEnrollmentTransfer"},HttpStatusCode.Conflict);
        await Refuse("wrong hash409","POST",main.Operation+"/approve",Decision(prepared,true) with{PayloadHash=new string('b',64)},HttpStatusCode.Conflict);
        await Refuse("stale revision409","POST",main.Operation+"/approve",Decision(prepared,true) with{Revision=5},HttpStatusCode.Conflict);
        await Refuse("frozen plan edit409","POST",main.Conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),1,"Change this plan."),HttpStatusCode.Conflict);
        await Fault("PentaTaskEnrollmentLifecycleApproved","approval audit rollback","POST",main.Operation+"/approve",Decision(prepared,true));
        await Db(async db=>{var row=await db.Batches.SingleAsync(x=>x.Id==main.Source.BatchId);row.Name="Renamed after lifecycle review";await db.SaveChangesAsync();return true;});
        var approved=await Approve(main,prepared);PentaRequire(approved.Labels==prepared.Labels&&approved.PayloadHash==prepared.PayloadHash,"Frozen labels changed after review.");Pass("renames do not replace frozen approved labels");
        await Fault("PentaTaskEnrollmentLifecycleChanged","update audit rollback","POST",main.Operation+"/execute",Decision(approved));
        var saved=await Value<PentaTaskEnrollmentLifecycleView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.Created);
        PentaRequire(saved.Receipt?.Enrollment.Id==main.Source.Id&&saved.Receipt.Enrollment.Status=="Paused"&&await Db(db=>db.Enrollments.CountAsync(x=>x.Id==main.Source.Id&&x.Status=="Paused"))==1,"Update did not commit exact result.");Pass("approved update and receipt commit atomically");
        var calls=planner.Calls;var recovered=await Value<PentaTaskEnrollmentLifecycleView>("GET",main.Operation,null,HttpStatusCode.OK);
        PentaRequire(recovered.Receipt==saved.Receipt&&calls==planner.Calls,"GET recovery redispatched or changed result.");Pass("GET-only update recovery");
        await Fault("PentaTaskEnrollmentLifecycleRecovered","recovery audit rollback","GET",main.Operation,null);
        var replay=await Value<PentaTaskEnrollmentLifecycleView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.OK);
        PentaRequire(replay.Receipt==saved.Receipt,"Idempotent execution changed receipt.");Pass("repeat execution returns same receipt without mutation");
        var history=await Value<PentaTaskHistory>("GET",main.Conversation,null,HttpStatusCode.OK);PentaRequire(history.CurrentTasks[0].GetProperty("status").GetString()=="succeeded","Completed lifecycle result not projected.");Pass("history projects verified lifecycle completion");
        await Value<EnrollmentSummary>("PUT",$"/api/academies/{academy}/enrollments/{main.Source.Id}",new UpdateEnrollmentRequest("Active",null,null),HttpStatusCode.OK);
        var historical=await Value<PentaTaskEnrollmentLifecycleView>("GET",main.Operation,null,HttpStatusCode.OK);PentaRequire(historical.Receipt==saved.Receipt,"Later legitimate status change erased historical receipt.");Pass("later Manual status change preserves historical receipt");
        var transfer=await Draft("transfer",true);var tp=await Prepare(transfer);var ta=await Approve(transfer,tp);
        await Fault("PentaTaskEnrollmentLifecycleChanged","transfer audit rolls back source and replacement","POST",transfer.Operation+"/execute",Decision(ta));
        var ts=await Value<PentaTaskEnrollmentLifecycleView>("POST",transfer.Operation+"/execute",Decision(ta),HttpStatusCode.Created);
        PentaRequire(ts.Receipt is { } receipt&&receipt.Enrollment.Id!=transfer.Source.Id&&receipt.Enrollment.BatchId==transfer.Target.Id&&
            await Db(db=>db.Enrollments.AnyAsync(x=>x.Id==transfer.Source.Id&&x.Status=="Transferred"))&&await Db(db=>db.Enrollments.CountAsync(x=>x.BatchId==transfer.Target.Id))==1,"Transfer did not retain exact source history/replacement.");Pass("transfer source and one replacement commit together");
        var tr=await Value<PentaTaskEnrollmentLifecycleView>("GET",transfer.Operation,null,HttpStatusCode.OK);PentaRequire(tr.Receipt==ts.Receipt,"Transfer recovery changed result.");Pass("GET-only transfer recovery");
        await Refuse("update route cannot read transfer operation404","GET",transfer.Operation.Replace("enrollment-transfers","enrollment-updates"),null,HttpStatusCode.NotFound);
        foreach(var isTransfer in new[]{false,true}) {
            var item=await Draft("cancel"+isTransfer,isTransfer);var p=await Prepare(item);var consent=await Approve(item,p);
            await Fault("PentaTaskEnrollmentLifecycleCancelled","cancellation audit rollback "+isTransfer,"POST",item.Operation+"/cancel",Decision(consent));
            var cancelled=await Value<PentaTaskEnrollmentLifecycleView>("POST",item.Operation+"/cancel",Decision(consent),HttpStatusCode.OK);
            PentaRequire(cancelled.Status=="Cancelled","Pending change was not cancelled.");Pass("approved cancellation "+isTransfer);
            await Refuse("cancelled request cannot execute "+isTransfer,"POST",item.Operation+"/execute",Decision(cancelled),HttpStatusCode.Conflict);
        }
        var stale=await Draft("stale");var sp=await Prepare(stale);
        await Db(async db=>{var row=await db.Enrollments.SingleAsync(x=>x.Id==stale.Source.Id);row.LifecycleReason="Changed outside reviewed request";await db.SaveChangesAsync();return true;});
        await Refuse("stale source at approval409","POST",stale.Operation+"/approve",Decision(sp,true),HttpStatusCode.Conflict);
        await Value<PentaTaskEnrollmentLifecycleView>("POST",stale.Operation+"/cancel",Decision(sp),HttpStatusCode.OK);
        var staleExecute=await Draft("stale-execute",true);var se=await Approve(staleExecute,await Prepare(staleExecute));
        await Db(async db=>{var row=await db.Enrollments.SingleAsync(x=>x.Id==staleExecute.Source.Id);row.LifecycleReason="Changed after approval";await db.SaveChangesAsync();return true;});
        await Refuse("stale source at execution409","POST",staleExecute.Operation+"/execute",Decision(se),HttpStatusCode.Conflict);
        await Value<PentaTaskEnrollmentLifecycleView>("POST",staleExecute.Operation+"/cancel",Decision(se),HttpStatusCode.OK);
        var revoked=await Draft("revoked");var rp=await Approve(revoked,await Prepare(revoked));
        await Auth(async db=>{var row=await db.Users.SingleAsync(x=>x.Id==actor);row.IsActive=false;await db.SaveChangesAsync();});
        await Refuse("inactive actor403","POST",revoked.Operation+"/execute",Decision(rp),HttpStatusCode.Forbidden);
        await Auth(async db=>{var row=await db.Users.SingleAsync(x=>x.Id==actor);row.IsActive=true;await db.SaveChangesAsync();});
        var membership=await Role();async Task<Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>> Role(){using var scope=original.Services.CreateScope();return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().UserRoles.AsNoTracking().SingleAsync(x=>x.UserId==actor);}
        await Auth(async db=>{db.UserRoles.Remove(await db.UserRoles.SingleAsync(x=>x.UserId==actor));await db.SaveChangesAsync();});
        await Refuse("revoked role403","GET",revoked.Operation,null,HttpStatusCode.Forbidden);
        await Auth(async db=>{db.UserRoles.Add(membership);await db.SaveChangesAsync();});
        var modules=await Db(db=>db.Academies.Where(x=>x.Id==academy).Select(x=>x.EnabledModulesJson).SingleAsync());
        await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);row.EnabledModulesJson="[]";await db.SaveChangesAsync();return true;});
        await Refuse("changed current module authority403","POST",revoked.Operation+"/execute",Decision(rp),HttpStatusCode.Forbidden);
        await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);row.EnabledModulesJson=modules;await db.SaveChangesAsync();return true;});
        await Value<PentaTaskEnrollmentLifecycleView>("POST",revoked.Operation+"/cancel",Decision(rp),HttpStatusCode.OK);
        var blocked=await Draft("full",true);await Db(async db=>{db.Enrollments.Add(new Enrollment{AcademyId=academy,StudentId=student,BatchId=blocked.Target.Id,Status="Waitlisted",StartDate=new(2026,12,1)});await db.SaveChangesAsync();return true;});
        await Refuse("existing waitlist prevents duplicate transfer409","POST",blocked.Operation+"/prepare",Preparation(),HttpStatusCode.Conflict);
        var prerequisite=await Draft("prerequisite",true);var pp=await Approve(prerequisite,await Prepare(prerequisite));
        await Db(async db=>{var advanced=new ProgramCourse{AcademyId=academy,Name="Life advanced"};var required=new ProgramCourse{AcademyId=academy,Name="Life prerequisite"};db.AddRange(advanced,required);db.Add(new CoursePrerequisite{AcademyId=academy,CourseId=advanced.Id,RequiredCourseId=required.Id,MustBeCompleted=true});var target=await db.Batches.SingleAsync(x=>x.Id==prerequisite.Target.Id);target.CourseId=advanced.Id;await db.SaveChangesAsync();return true;});
        await Refuse("new prerequisite at execution409","POST",prerequisite.Operation+"/execute",Decision(pp),HttpStatusCode.Conflict);
        await Value<PentaTaskEnrollmentLifecycleView>("POST",prerequisite.Operation+"/cancel",Decision(pp),HttpStatusCode.OK);
        var scoped=await Draft("foreign");await Db(async db=>{var row=await db.Enrollments.SingleAsync(x=>x.Id==scoped.Source.Id);row.AcademyId=foreign;row.StudentId=foreignStudent;await db.SaveChangesAsync();return true;});
        await Refuse("foreign source enrollment404","POST",scoped.Operation+"/prepare",Preparation(),HttpStatusCode.NotFound);
        var sourceChoice=await Value<PentaTaskReferences>("GET",$"/api/academies/{academy}/penta/chat/tasks/references?entity=enrollment&query=Isolated",null,HttpStatusCode.OK);
        PentaRequire(sourceChoice.Options.Count>0&&sourceChoice.Options.All(x=>!x.Label.Contains("Isolated-B")),"Reference lookup leaked foreign source.");Pass("scoped searchable enrollment choices");
        await Refuse("teacher cannot search enrollment references403","GET",$"/api/academies/{academy}/penta/chat/tasks/references?entity=enrollment&query=Isolated",null,HttpStatusCode.Forbidden,auth:teacher);
        for(var attempt=1;attempt<=5;attempt++) {
            var email=$"qa-life-race-{attempt}@example.invalid";await CreateAccessActorAsync(original,email,"AcademyAdmin",academy);bearer=await LoginAsync(baseClient,email,"Synthetic!39Ab");
            var race=await Draft("race"+attempt,true,await Source("race"+attempt,1));var ready=await Approve(race,await Prepare(race));
            var competing=await Db(async db=>{var s=new Student{AcademyId=academy,FirstName="Race",LastName="Learner"+attempt};db.Add(s);await db.SaveChangesAsync();return s.Id;});
            var pair=await Task.WhenAll(Send("POST",race.Operation+"/execute",Decision(ready)),Send("POST",$"/api/academies/{academy}/enrollments",new CreateEnrollmentRequest(competing,race.Target.Id,new(2026,12,20),"Active")));
            using(pair[0])using(pair[1])PentaRequire(pair.Select(x=>(int)x.StatusCode).Order().SequenceEqual(new[]{201,409}),"Mixed transfer/Manual race must be201/409 without429.");
            PentaRequire(await Db(db=>db.Enrollments.CountAsync(x=>x.AcademyId==academy&&x.BatchId==race.Target.Id&&x.Status=="Active"))==1,"Capacity race admitted more than one learner.");
            Pass($"mixed transfer/Manual capacity race {attempt}:201/409, one active target, no429");
        }
        var expired=await Draft("expired");var ep=await Approve(expired,await Prepare(expired));clock.Value=clock.Value.AddMinutes(11);
        await Refuse("expired operation410","GET",expired.Operation,null,HttpStatusCode.Gone);
        var renewed=expired with{Operation=expired.Operation[..(expired.Operation.LastIndexOf('/')+1)]+Guid.NewGuid()};
        var fresh=await Prepare(renewed);PentaRequire(fresh.Status=="Prepared"&&fresh.ApprovalId is null,"Expired approval was reused.");Pass("expired pending action allows a fresh explicit review");
        PentaRequire(money==await Money(),"Lifecycle changed financial ledger rows.");Pass("financial ledger unchanged");
        PentaRequire(checks==50,"All fifty lifecycle SQL checks are required.");
        Console.WriteLine($"PASS: TASKLIFE REGRESSION {checks}/{checks};5/5 mixed transfer/Manual races; scripted planner only.");
    }
}
