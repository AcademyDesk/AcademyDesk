using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Scripted interpreter only: these are genuine Identity/API/SQL guard checks,
    // not model understanding or actual conversational acceptance.
    private sealed class ClassTaskQaPlanner : IPentaTaskPlanner
    {
        internal Guid Target; internal string Tool=PentaTaskCatalog.ClassCreate, Mode="InPerson";
        internal DateTime Start; internal string? Room="QA classroom"; internal int Calls;
        public Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request,CancellationToken token)
        {
            Calls++; object F(string kind,object value)=>new{kind,value};
            var fields=new Dictionary<string,object>{[Tool==PentaTaskCatalog.ClassCreate?"BatchId":"SessionId"]=F("reference",Target.ToString("D")),
                ["StartUtc"]=F("text",Start.ToString("O")),["EndUtc"]=F("text",Start.AddHours(1).ToString("O")),["DeliveryMode"]=F("text",Mode)};
            if(Room is not null)fields[Mode=="InPerson"?"RoomName":"MeetingLink"]=F("text",Room);
            return Task.FromResult(new PentaTaskPlannerOutcome(JsonSerializer.SerializeToElement(new{
                contract=PentaTaskDialogue.Contract,request_ref=request.GetProperty("request_ref").GetString(),kind="create",
                plan=new{contract=PentaTaskPlanning.Contract,base_revision=0,steps=new[]{new{id="class",tool_key=Tool,tool_revision=1,fields,bindings=new Dictionary<string,object>(),depends_on=Array.Empty<string>()}}},edits=Array.Empty<object>()})));
        }
    }
    private sealed record ClassTaskCase(string Conversation,string Operation,string Tool,Batch Batch,Guid? Existing,DateTime Start);
    private static async Task VerifyPentaTaskClassAsync(QaApiFactory original,HttpClient baseClient,QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> work){using var scope=original.Services.CreateScope();return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());}
        async Task Auth(Func<IdentityDbContext,Task> work){using var scope=original.Services.CreateScope();await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());}
        var academy=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy A").Select(x=>x.Id).SingleAsync());
        var course=await Db(db=>db.Courses.Where(x=>x.AcademyId==academy).Select(x=>x.Id).SingleAsync());
        var actor=await CreateAccessActorAsync(original,"qa-task-class@example.invalid","AcademyAdmin",academy);
        await CreateAccessActorAsync(original,"qa-task-class-other@example.invalid","AcademyAdmin",academy);
        var bearer=await LoginAsync(baseClient,"qa-task-class@example.invalid","Synthetic!39Ab");
        var other=await LoginAsync(baseClient,"qa-task-class-other@example.invalid","Synthetic!39Ab");
        var teacher=await LoginAsync(baseClient,"qa-teacher-a@example.invalid","Synthetic!39Ab");
        var foreign=await LoginAsync(baseClient,"qa-admin-b@example.invalid","Synthetic!39Ab");
        var flags=new Dictionary<string,string?>{["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Tasks:BatchCreationEnabled"]="true",
            ["Penta:Tasks:ResultCoordinationEnabled"]="true",["Penta:Tasks:ClassSessionSchedulingEnabled"]="true",["Penta:Tasks:ClassSessionReschedulingEnabled"]="true"};
        var planner=new ClassTaskQaPlanner();var clock=new BatchTaskQaClock();
        using var factory=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock);using var client=factory.CreateClient();
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new{invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()}));
        async Task<string> People(){using var scope=original.Services.CreateScope();var id=scope.ServiceProvider.GetRequiredService<IdentityDbContext>();return JsonSerializer.Serialize(new{users=await id.Users.AsNoTracking().OrderBy(x=>x.Id).Select(x=>new{x.Id,x.IsActive,x.SecurityStamp}).ToArrayAsync(),roles=await id.UserRoles.AsNoTracking().OrderBy(x=>x.UserId).ThenBy(x=>x.RoleId).ToArrayAsync()});}
        var money=await Money();var people=await People();
        var root=$"/api/academies/{academy}/penta/chat/tasks/conversations";var checks=new List<string>();var slot=0;
        void Pass(string label){checks.Add(label);Console.WriteLine("PASS: TASKCLASS "+label);}
        async Task<HttpResponseMessage> Send(string method,string path,object? body=null,string? auth=null,bool anonymous=false,HttpClient? host=null){
            using var request=new HttpRequestMessage(new HttpMethod(method),path);if(!anonymous)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",auth??bearer);
            if(body is not null)request.Content=JsonContent.Create(body);return await(host??client).SendAsync(request);}
        async Task<T> Value<T>(string method,string path,object? body,HttpStatusCode status){using var response=await Send(method,path,body);RequireFinanceStatus(response,status,"task class "+method);return(await response.Content.ReadFromJsonAsync<T>())!;}
        async Task<string> Snapshot()=>await Db(async db=>JsonSerializer.Serialize(await db.ClassSessions.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()));
        async Task Refuse(string label,string method,string path,object? body,HttpStatusCode status,string? auth=null,bool anonymous=false,HttpClient? host=null){
            var before=await Snapshot();using var response=await Send(method,path,body,auth,anonymous,host);RequireFinanceStatus(response,status,label);PentaRequire(before==await Snapshot(),label+" changed a class row.");Pass(label);}
        async Task<ClassTaskCase> Draft(bool move=false,string mode="InPerson"){
            var batch=new Batch{AcademyId=academy,CourseId=course,Name="QA task class "+(++slot),Capacity=8};var start=clock.GetUtcNow().UtcDateTime.Date.AddDays(60+slot).AddHours(10);
            Guid? existing=null;await Db(async db=>{db.Batches.Add(batch);if(move){var row=new ClassSession{AcademyId=academy,BatchId=batch.Id,StartUtc=start,EndUtc=start.AddHours(1),DeliveryMode="InPerson",RoomName="QA old classroom",Status="scheduled"};db.ClassSessions.Add(row);existing=row.Id;}await db.SaveChangesAsync();return true;});
            planner.Tool=move?PentaTaskCatalog.ClassReschedule:PentaTaskCatalog.ClassCreate;planner.Target=existing??batch.Id;planner.Start=move?start.AddHours(3):start;planner.Mode=mode;planner.Room=mode=="InPerson"?"QA classroom":"https://meet.example.invalid/class-"+slot;
            var session=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);var conversation=root+"/"+session.ConversationId;
            var turn=await Value<PentaTaskTurnReceipt>("POST",conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,"Schedule the selected class reference "+planner.Target.ToString("D")),HttpStatusCode.Created);
            PentaRequire(turn.Kind=="DRAFT","Scripted class planner did not produce a valid draft.");
            return new(conversation,conversation+"/"+(move?"class-reschedules":"class-sessions")+"/"+Guid.NewGuid(),planner.Tool,batch,existing,planner.Start);}
        static PentaTaskClassPreparation Prep()=>new(1,"class");
        static PentaTaskClassDecision Decision(PentaTaskClassView view,bool approve=false)=>new(view.Revision,view.PayloadHash,view.ApprovalId,
            approve?(view.Tool==PentaTaskCatalog.ClassCreate?PentaClassSessionSchedulingWorkflow.ApprovalIntent:PentaClassSessionSchedulingWorkflow.RescheduleIntent):null);
        async Task<PentaTaskClassView> Prepare(ClassTaskCase item)=>await Value<PentaTaskClassView>("POST",item.Operation+"/prepare",Prep(),HttpStatusCode.Created);
        async Task<PentaTaskClassView> Approve(ClassTaskCase item,PentaTaskClassView view)=>await Value<PentaTaskClassView>("POST",item.Operation+"/approve",Decision(view,true),HttpStatusCode.OK);
        async Task Fault(string action,string label,string path,object body){var fault=new EnrollmentSharedAuditFault(action);using var bad=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedClock:clock,isolatedDomainInterceptor:fault);using var http=bad.CreateClient();await Refuse(label,"POST",path,body,HttpStatusCode.ServiceUnavailable,host:http);PentaRequire(fault.Hits==1,"Class audit fault was not reached.");}
        var main=await Draft();
        using(var off=new QaApiFactory(manifest,new Dictionary<string,string?>(flags){["Penta:Tasks:ClassSessionSchedulingEnabled"]="false"},isolatedTaskPlanner:planner))using(var http=off.CreateClient())await Refuse("disabled adapter404","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.NotFound,host:http);
        await Refuse("anonymous401","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Unauthorized,anonymous:true);
        await Refuse("teacher403","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Forbidden,auth:teacher);
        await Refuse("foreign tenant403","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.Forbidden,auth:foreign);
        await Refuse("other actor404","POST",main.Operation+"/prepare",Prep(),HttpStatusCode.NotFound,auth:other);
        await Refuse("payload role injection400","POST",main.Operation+"/prepare",new{expectedVersion=1,stepId="class",role="Owner",payload="untrusted"},HttpStatusCode.BadRequest);
        await Fault("PentaTaskClassSessionPrepared","prepare audit rollback",main.Operation+"/prepare",Prep());
        var prepared=await Prepare(main);PentaRequire(prepared.Plan.BatchId==main.Batch.Id&&prepared.Plan.StartUtc==main.Start&&prepared.Plan.Id==Guid.Empty&&prepared.Labels.Batch==main.Batch.Name,"Class review details incorrect.");Pass("exact create plan and scoped labels");
        await Refuse("unapproved execution409","POST",main.Operation+"/execute",Decision(prepared),HttpStatusCode.Conflict);
        await Refuse("wrong intent409","POST",main.Operation+"/approve",Decision(prepared,true) with{Intent="ApproveClassSessionReschedule"},HttpStatusCode.Conflict);
        await Refuse("wrong hash409","POST",main.Operation+"/approve",Decision(prepared,true) with{PayloadHash=new string('b',64)},HttpStatusCode.Conflict);
        await Refuse("stale revision409","POST",main.Operation+"/approve",Decision(prepared,true) with{Revision=5},HttpStatusCode.Conflict);
        await Refuse("bound plan prompt409","POST",main.Conversation+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),1,"List teachers and edit the class."),HttpStatusCode.Conflict);
        await Fault("PentaTaskClassSessionApproved","approval audit rollback",main.Operation+"/approve",Decision(prepared,true));
        await Db(async db=>{var batch=await db.Batches.SingleAsync(x=>x.Id==main.Batch.Id);batch.Name="Renamed after review";await db.SaveChangesAsync();return true;});
        var approved=await Approve(main,prepared);PentaRequire(approved.Labels==prepared.Labels,"Frozen class labels changed.");Pass("review labels frozen across rename");
        await Fault("PentaTaskClassSessionSaved","execution audit rolls back domain write",main.Operation+"/execute",Decision(approved));
        var saved=await Value<PentaTaskClassView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.Created);
        PentaRequire(saved.Receipt is not null&&saved.Receipt.Session.BatchId==main.Batch.Id&&saved.Receipt.Session.Id!=Guid.Empty,"Class receipt incorrect.");Pass("one actual scheduled class and attributed receipt");
        var before=await Snapshot();var replay=await Value<PentaTaskClassView>("POST",main.Operation+"/execute",Decision(approved),HttpStatusCode.OK);
        var read=await Value<PentaTaskClassView>("GET",main.Operation,null,HttpStatusCode.OK);PentaRequire(replay.Receipt==saved.Receipt&&read.Receipt==saved.Receipt&&before==await Snapshot(),"Recovery changed class state.");Pass("lost reply GET and duplicate execute keep one result");
        var history=await Value<PentaTaskHistory>("GET",main.Conversation,null,HttpStatusCode.OK);PentaRequire(history.CurrentTasks[0].GetProperty("status").GetString()=="succeeded","Class outcome not coordinated.");Pass("verified result reaches task history");
        await Refuse("completed cancellation409","POST",main.Operation+"/cancel",Decision(saved),HttpStatusCode.Conflict);
        var canceled=await Draft();var cancelPrepared=await Prepare(canceled);await Value<PentaTaskClassView>("POST",canceled.Operation+"/cancel",Decision(cancelPrepared),HttpStatusCode.OK);
        await Refuse("cancelled execution409","POST",canceled.Operation+"/execute",Decision(cancelPrepared),HttpStatusCode.Conflict);
        var expired=await Draft();var exp=await Prepare(expired);var oldClock=clock.Value;clock.Value=clock.Value.AddMinutes(11);
        await Refuse("expired approval410","POST",expired.Operation+"/approve",Decision(exp,true),HttpStatusCode.Gone);clock.Value=oldClock;
        var move=await Draft(true,"Online");var movePrepared=await Prepare(move);PentaRequire(movePrepared.Plan.Id==move.Existing&&movePrepared.Plan.DeliveryMode=="Online"&&movePrepared.Plan.RoomName!.StartsWith("https://"),"Move preview incorrect.");Pass("reschedule keeps identity and previews meeting link");
        var moveApproved=await Approve(move,movePrepared);var moved=await Value<PentaTaskClassView>("POST",move.Operation+"/execute",Decision(moveApproved),HttpStatusCode.Created);
        PentaRequire(moved.Receipt!.Session.Id==move.Existing&&moved.Receipt.Session.StartUtc==move.Start&&moved.Receipt.Session.DeliveryMode=="Online","Wrong moved result.");Pass("actual reschedule commits same class identity");
        var stale=await Draft(true);var stalePrepared=await Prepare(stale);await Db(async db=>{var row=await db.ClassSessions.SingleAsync(x=>x.Id==stale.Existing);row.StartUtc=row.StartUtc.AddMinutes(1);row.UpdatedAtUtc=DateTime.UtcNow;await db.SaveChangesAsync();return true;});
        await Refuse("Manual source change409","POST",stale.Operation+"/approve",Decision(stalePrepared,true),HttpStatusCode.Conflict);
        var revoked=await Draft();var revokePrepared=await Prepare(revoked);string? stamp=null;await Auth(async id=>{var user=await id.Users.SingleAsync(x=>x.Id==actor);stamp=user.SecurityStamp;user.SecurityStamp=Guid.NewGuid().ToString();await id.SaveChangesAsync();});
        await Refuse("current stamp revocation401","POST",revoked.Operation+"/approve",Decision(revokePrepared,true),HttpStatusCode.Unauthorized);await Auth(async id=>{var user=await id.Users.SingleAsync(x=>x.Id==actor);user.SecurityStamp=stamp;await id.SaveChangesAsync();});
        Guid roleId=Guid.Empty;await Auth(async id=>{var role=await id.UserRoles.SingleAsync(x=>x.UserId==actor);roleId=role.RoleId;id.UserRoles.Remove(role);await id.SaveChangesAsync();});
        await Refuse("current stored role revocation403","POST",revoked.Operation+"/approve",Decision(revokePrepared,true),HttpStatusCode.Forbidden);
        await Auth(async id=>{id.UserRoles.Add(new(){UserId=actor,RoleId=roleId});await id.SaveChangesAsync();});
        string modules="";await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);modules=row.EnabledModulesJson;row.EnabledModulesJson="[\"Students\"]";await db.SaveChangesAsync();return true;});
        await Refuse("current module revocation403","POST",revoked.Operation+"/approve",Decision(revokePrepared,true),HttpStatusCode.Forbidden);
        await Db(async db=>{var row=await db.Academies.SingleAsync(x=>x.Id==academy);row.EnabledModulesJson=modules;await db.SaveChangesAsync();return true;});
        var choices=await Value<PentaTaskReferences>("GET",$"/api/academies/{academy}/penta/chat/tasks/references?entity=class-session&query=QA",null,HttpStatusCode.OK);
        PentaRequire(choices.Options.Any(x=>x.Id==moved.Receipt!.Session.Id&&x.Label.Contains("UTC")),"Scoped current class choice missing.");Pass("future class choices include UTC and scoped identities");
        for(var race=0;race<3;race++){
            var item=await Draft();var draft=await Prepare(item);var authorization=await Approve(item,draft);
            var manual=new CreateClassSessionRequest(item.Batch.Id,null,null,item.Start,item.Start.AddHours(1),"InPerson","QA classroom");
            var outcomes=await Task.WhenAll(Send("POST",item.Operation+"/execute",Decision(authorization)),Send("POST",$"/api/academies/{academy}/sessions",manual));
            try{Console.WriteLine("TASKCLASS RACE statuses="+string.Join(",",outcomes.Select(x=>(int)x.StatusCode)));PentaRequire(outcomes.Count(x=>x.StatusCode==HttpStatusCode.Created)==1&&outcomes.Count(x=>x.StatusCode==HttpStatusCode.Conflict)==1,"Mixed scheduling race did not serialize.");
                PentaRequire(await Db(db=>db.ClassSessions.CountAsync(x=>x.AcademyId==academy&&x.BatchId==item.Batch.Id))==1,"Mixed scheduling race duplicated class.");Pass("Manual AI same-slot race "+(race+1));}finally{foreach(var response in outcomes)response.Dispose();}}
        PentaRequire(money==await Money(),"Class operations changed financial rows.");Pass("financial rows and exact totals unchanged");
        PentaRequire(people==await People(),"Class operations changed Identity state.");Pass("Identity users stamps and memberships unchanged");
        PentaRequire(planner.Calls>0&&checks.Count==34,"Class acceptance coverage incomplete.");
        Console.WriteLine($"PASS: TASKCLASS REGRESSION {checks.Count}/{checks.Count}; real Identity disposable SQL and three Manual races; synthetic planner only.");
        await File.WriteAllTextAsync(Path.Combine(manifest.Root,"task-class-checks.json"),JsonSerializer.Serialize(new{checks,actualModel=false,manualRaces=3}));
    }
}
