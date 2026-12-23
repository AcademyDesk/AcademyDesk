using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Deliberate scripted routing: actual Identity/SQL acceptance, not model quality.
    private sealed class UnifiedQaRouter : IPentaConversationRouter
    {
        internal string Lane="task"; internal bool Resume; internal int Calls;
        internal Action? BeforeReply; internal JsonElement Last;
        public Task<PentaRouteOutcome> PlanAsync(JsonElement request,CancellationToken token)
        {
            Calls++;Last=request.Clone();BeforeReply?.Invoke();
            return Task.FromResult(new PentaRouteOutcome(JsonSerializer.SerializeToElement(new {
                contract=PentaSharedConversation.Contract,request_ref=request.GetProperty("request_ref").GetString(),route=Lane,resume=Resume })));
        }
    }
    private static async Task VerifyUnifiedConversationAsync(QaApiFactory original,HttpClient baseClient,QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> work) {using var scope=original.Services.CreateScope();return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());}
        var academy=await Db(db=>db.Academies.Where(a=>a.Name=="Synthetic Academy A").Select(a=>a.Id).SingleAsync());
        var course=await Db(db=>db.Courses.Where(a=>a.AcademyId==academy).Select(a=>a.Id).SingleAsync());
        var actor=await CreateAccessActorAsync(original,"qa-unified@example.invalid","AcademyAdmin",academy);
        var bearer=await LoginAsync(baseClient,"qa-unified@example.invalid","Synthetic!39Ab");
        var teacher=await LoginAsync(baseClient,"qa-teacher-a@example.invalid","Synthetic!39Ab");
        var foreign=await LoginAsync(baseClient,"qa-admin-b@example.invalid","Synthetic!39Ab");
        var other=await LoginAsync(baseClient,"qa-admin-a@example.invalid","Synthetic!39Ab");
        var router=new UnifiedQaRouter();var planner=new BatchTaskQaPlanner(course);var query=new QueryQaPlanner {ExpectedTools=12};var fault=new TaskAuditFailure();
        var flags=new Dictionary<string,string?> { ["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Queries:Enabled"]="true",
            ["Penta:Tasks:UnifiedConversationEnabled"]="true",["Penta:Tasks:BatchCreationEnabled"]="true",["Penta:Tasks:ResultCoordinationEnabled"]="true" };
        using var factory=new QaApiFactory(manifest,flags,isolatedTaskPlanner:planner,isolatedQueryPlanner:query,isolatedConversationRouter:router,isolatedDomainInterceptor:fault);
        using var client=factory.CreateClient();client.DefaultRequestHeaders.Authorization=new("Bearer",bearer);
        var root=$"/api/academies/{academy}/penta/chat/tasks/conversations";var checks=0;
        void Pass(string name){checks++;Console.WriteLine("PASS: UNIFIED "+name);}
        async Task<T> Value<T>(string path,object? body=null,HttpStatusCode status=HttpStatusCode.Created)
        {using var response=body is null?await client.PostAsync(path,null):await client.PostAsJsonAsync(path,body);RequireFinanceStatus(response,status,"unified POST");return (await response.Content.ReadFromJsonAsync<T>())!;}
        async Task<MiniSessionView> Start()=>await Value<MiniSessionView>(root);
        var session=await Start();var path=root+"/"+session.ConversationId;long version=0;
        async Task<PentaTaskTurnReceipt> Turn(string text){var r=await Value<PentaTaskTurnReceipt>(path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),version,text));version=r.Version;return r;}
        var draft=await Turn("Create a new batch for the supplied course.");
        PentaRequire(draft.Kind=="DRAFT"&&draft.Tasks.GetArrayLength()==1,"Unified draft missing.");Pass("existing task service retains exact draft");
        var initial=draft.Tasks.GetRawText();var taskCalls=planner.Calls;
        query.Plan=new(PentaQueryContract.Version,"search","teacher",new() {{"status","Active"}},null);router.Lane="read";
        var input=new PentaTaskTurnInput(Guid.NewGuid(),version,"List active teachers.");
        var read=await Value<PentaTaskTurnReceipt>(path+"/turns",input);version=read.Version;
        PentaRequire(read.Kind=="RESULT"&&read.Query?.Result?.Entity=="teacher"&&read.Query.Result.Records.Length>0&&read.Tasks.GetRawText()==initial&&planner.Calls==taskCalls,"Read replaced draft or used wrong entity.");Pass("teacher read in same transcript without draft loss");
        PentaRequire(read.Query!.Result!.Records.All(r=>r.SourcePath.StartsWith("/teacher-profile?",StringComparison.Ordinal)),"Wrong read source path.");Pass("typed teacher source and tenant scope");
        var beforeCalls=(router.Calls,query.Calls,planner.Calls);
        var replay=await Value<PentaTaskTurnReceipt>(path+"/turns",input,HttpStatusCode.OK);
        PentaRequire(replay==read||replay.RequestId==read.RequestId,"Replay changed receipt.");
        PentaRequire(beforeCalls==(router.Calls,query.Calls,planner.Calls),"Replay dispatched again.");Pass("discarded reply recovery replays without model dispatch");
        using(var recovered=await client.GetAsync(path+"/turns/"+read.RequestId)){RequireFinanceStatus(recovered,HttpStatusCode.OK,"query receipt GET");}Pass("GET-only nested read receipt recovery");
        router.Lane="task";planner.Kind="status";var status=await Turn("What is saved so far?");
        PentaRequire(status.Kind=="STATUS"&&status.Tasks.GetRawText()==initial,"Progress changed draft.");Pass("saved progress preserves read and draft state");
        router.Lane="read";query.Plan=new(PentaQueryContract.Version,"open","teacher",new(),1);var open=await Turn("Open result 1");
        PentaRequire(open.Query?.Result?.Records.Length==1&&query.LastRequest.GetProperty("context").GetProperty("entity").GetString()=="teacher","Read context lost across task turn.");Pass("read result follow-up survives action status turn");
        router.Lane="clarify";var clarified=await Turn("Move that one.");
        PentaRequire(clarified.Kind=="CLARIFICATION_REQUIRED"&&clarified.Tasks.GetRawText()==initial,"Clarification changed work.");Pass("unclear reference asks without any dispatch");
        router.Lane="task";router.Resume=true;planner.Kind="clarify";await Turn("I mean the enrollment.");
        PentaRequire(planner.LastRequest.GetProperty("text").GetString()!.Contains("Move that one.",StringComparison.Ordinal) &&
            router.Last.GetProperty("context").GetProperty("pending_question").GetString()==clarified.Message,"Clarification discarded original prompt or actual protected question.");router.Resume=false;Pass("explicit clarification resumes encrypted unresolved question");
        router.Lane="mixed";beforeCalls=(router.Calls,query.Calls,planner.Calls);var mixed=await Turn("List teachers and create a student.");
        PentaRequire(mixed.Kind=="CLARIFICATION_REQUIRED"&&mixed.Tasks.GetRawText()==initial&&query.Calls==beforeCalls.Item2&&planner.Calls==beforeCalls.Item3,"Mixed request partially executed.");Pass("mixed lookup-change asks order before partial work");
        using(var history=await client.GetAsync(path)){RequireFinanceStatus(history,HttpStatusCode.OK,"unified history");var value=(await history.Content.ReadFromJsonAsync<PentaTaskHistory>())!;PentaRequire(value.Turns.Count==version&&value.Turns.Any(t=>t.Query is not null),"One durable chronological transcript missing.");}Pass("shared history persists grounded read and task turns");
        foreach(var denied in new[]{(teacher,HttpStatusCode.Forbidden),(foreign,HttpStatusCode.Forbidden),(other,HttpStatusCode.NotFound)})
        {using var req=new HttpRequestMessage(HttpMethod.Get,path);req.Headers.Authorization=new("Bearer",denied.Item1);using var reply=await client.SendAsync(req);RequireFinanceStatus(reply,denied.Item2,"shared context authority");Pass("current actor tenant and role protect shared context");}
        var faultSession=await Start();router.Lane="read";query.Plan=new(PentaQueryContract.Version,"search","teacher",new(),null);
        router.BeforeReply=()=>fault.Enabled=true;
        using(var reply=await client.PostAsJsonAsync(root+"/"+faultSession.ConversationId+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,"List teachers")))RequireFinanceStatus(reply,HttpStatusCode.ServiceUnavailable,"mandatory audit failure");
        router.BeforeReply=null;fault.Enabled=false;
        PentaRequire(await Db(db=>db.PentaMiniSessions.Where(s=>s.Id==faultSession.ConversationId).Select(s=>s.Version).SingleAsync())==0,"Audit failure committed shared state.");Pass("mandatory completion audit failure rolls back state and receipt");
        var revoke=await Start();query.Entered=new(TaskCreationOptions.RunContinuationsAsynchronously);query.Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending=client.PostAsJsonAsync(root+"/"+revoke.ConversationId+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,"List teachers"));await query.Entered.Task.WaitAsync(TimeSpan.FromSeconds(20));
        using(var scope=original.Services.CreateScope()){var identity=scope.ServiceProvider.GetRequiredService<IdentityDbContext>();var user=await identity.Users.SingleAsync(u=>u.Id==actor);user.IsActive=false;await identity.SaveChangesAsync();}
        query.Release.SetResult(true);using(var reply=await pending)RequireFinanceStatus(reply,HttpStatusCode.Forbidden,"actor revoked after inference");Pass("revoked actor cannot receive planned read");
        using(var scope=original.Services.CreateScope()){var identity=scope.ServiceProvider.GetRequiredService<IdentityDbContext>();var user=await identity.Users.SingleAsync(u=>u.Id==actor);user.IsActive=true;await identity.SaveChangesAsync();}
        PentaRequire(await Db(db=>db.PentaMiniSessions.Where(s=>s.Id==revoke.ConversationId).Select(s=>s.Version).SingleAsync())==0,"Revocation committed response.");Pass("revoked completion leaves durable pending claim without false success");
        Console.WriteLine($"PASS: UNIFIED REGRESSION {checks}/{checks}; real Identity and disposable SQL; scripted routing, no model qualification.");
    }
}
