using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Security;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

internal static partial class SqlHarnessEntryPoint
{
    private sealed class NativeTaskObserver : IPentaTaskPlanner
    {
        internal IPentaTaskPlanner Inner = null!; internal int Calls; internal string Source = "";
        internal TaskCompletionSource<bool>? Completed, Release;
        public async Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls); var result = await Inner.PlanAsync(request, token);
            PentaRequire(result.Proposal is { } proposal && proposal.GetProperty("kind").GetString() == "create" && result.Runtime is not null && result.TaskSourceSha256 == Source, "Actual task source/interpretation failed.");
            Completed?.TrySetResult(true); if (Release is { } release) await release.Task.WaitAsync(token); return result;
        }
    }
    private sealed class NativeTaskAuditFault : SaveChangesInterceptor
    {
        internal string? Action;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (Action is not null && data.Context?.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == Action) == true)
                throw new InvalidOperationException("Synthetic mandatory task audit failure.");
            return base.SavingChangesAsync(data, result, token);
        }
    }
    private static async Task VerifyNativeTaskSecurityAsync(QaRunManifest manifest)
    {
        var url = TaskDemoLoopback(Environment.GetEnvironmentVariable("QA_DEMO_TASK_URL"));
        var source = Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE") ?? "";
        PentaRequire(Regex.IsMatch(source, "^[0-9a-f]{64}$") && Guid.TryParseExact(Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), "N", out _), "Native task security requires source and owned parent.");
        PentaRequire(typeof(PentaTaskPlannerProvider).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is null, "Unrelated DTO entered source-only API.");
        var observer = new NativeTaskObserver { Source = source }; var fault = new NativeTaskAuditFault();
        using var factory = new QaApiFactory(manifest, new Dictionary<string, string?> {
            ["Penta:Enabled"]="true",["Penta:Tasks:Enabled"]="true",["Penta:Tasks:BaseUrl"]=url,
            ["Penta:Tasks:BatchCreationEnabled"]="true",["Penta:Tasks:ResultCoordinationEnabled"]="true",["Penta:Tasks:StudentCreationEnabled"]="true" },
            isolatedTaskPlanner:observer, isolatedDomainInterceptor:fault);
        using var client = factory.CreateClient(); client.Timeout = TimeSpan.FromSeconds(150);
        using var http = new HttpClient(new SocketsHttpHandler { UseProxy=false, AllowAutoRedirect=false }) { Timeout=TimeSpan.FromSeconds(140) };
        observer.Inner = new PentaTaskPlannerProvider(http, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        PentaRequire(factory.PreflightPassed,"Owned SQL guard required.");
        var tenant = new Academy { Name="Synthetic native task school",EnabledModulesJson=JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional")) };
        var foreignTenant = new Academy { Name="Separate synthetic task school" };
        var original = new Student { AcademyId=tenant.Id,FirstName="Synthetic",LastName="Existing" };
        var invoice = new Invoice { AcademyId=tenant.Id,StudentId=original.Id,InvoiceNumber="TASK-SECURITY",TotalAmount=1000m,Currency="INR" };
        var actor = new ApplicationUser { UserName="task-owner@example.invalid",Email="task-owner@example.invalid",EmailConfirmed=true,AcademyId=tenant.Id,IsActive=true };
        var other = new ApplicationUser { UserName="task-other@example.invalid",Email="task-other@example.invalid",EmailConfirmed=true,AcademyId=tenant.Id,IsActive=true };
        var foreign = new ApplicationUser { UserName="task-foreign@example.invalid",Email="task-foreign@example.invalid",EmailConfirmed=true,AcademyId=foreignTenant.Id,IsActive=true };
        var password="Local!9"+Guid.NewGuid().ToString("N");
        await using(var s=factory.Services.CreateAsyncScope()) {
            var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();db.AddRange(tenant,foreignTenant,original,invoice,new Payment { AcademyId=tenant.Id,InvoiceId=invoice.Id,Amount=600m,Currency="INR",Status="Reconciled" });await db.SaveChangesAsync();
            var roles=s.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();if(!await roles.RoleExistsAsync("Owner"))PentaRequire((await roles.CreateAsync(new ApplicationRole { Name="Owner",IsSystemRole=true })).Succeeded,"Role setup failed.");
            var users=s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();foreach(var user in new[]{actor,other,foreign})PentaRequire((await users.CreateAsync(user,password)).Succeeded&&(await users.AddToRoleAsync(user,"Owner")).Succeeded,"Identity setup failed.");
        }
        var bearer=await LoginAsync(client,actor.Email!,password);var otherBearer=await LoginAsync(client,other.Email!,password);var foreignBearer=await LoginAsync(client,foreign.Email!,password);
        var root=$"/api/academies/{tenant.Id}/penta/chat/tasks/conversations";var checks=new List<string>();string? current=null;
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> f) { await using var s=factory.Services.CreateAsyncScope();return await f(s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task<string> Snapshot()=>await Db(async db=>JsonSerializer.Serialize(new { students=await db.Students.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),guardians=await db.Guardians.AsNoTracking().ToArrayAsync(),drafts=await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),audits=await db.AuditLogs.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),sessions=await db.PentaMiniSessions.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),turns=await db.PentaMiniTurns.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync() }));
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new { invoices=await db.Invoices.AsNoTracking().ToArrayAsync(),payments=await db.Payments.AsNoTracking().ToArrayAsync() }));
        async Task<HttpResponseMessage> Send(string method,string path,object? body=null,string? token=null) { using var request=new HttpRequestMessage(new HttpMethod(method),path);request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token??bearer);if(body is not null)request.Content=JsonContent.Create(body);return await client.SendAsync(request); }
        async Task<T> Value<T>(string method,string path,object? body,HttpStatusCode status) { using var r=await Send(method,path,body);RequireFinanceStatus(r,status,"native task "+method);return(await r.Content.ReadFromJsonAsync<T>())!; }
        async Task Step(string label,Func<Task> body) { current=label;try{await body().WaitAsync(TimeSpan.FromSeconds(140));}catch{client.CancelPendingRequests();observer.Release?.TrySetResult(true);throw;}checks.Add(label);Console.WriteLine("PASS: TASKSECURITY "+label); }
        async Task Refuse(string method,string path,object? body,HttpStatusCode status,string? token=null) { var before=await Snapshot();var calls=observer.Calls;using var r=await Send(method,path,body,token);RequireFinanceStatus(r,status,"native task refusal");PentaRequire(await Snapshot()==before&&observer.Calls==calls,"Refusal mutated state or dispatched the model."); }
        async Task Mutate(string mode,bool revoked) { await using var s=factory.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();var users=s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if(mode is "actor" or "role") { var user=(await users.FindByIdAsync(actor.Id.ToString()))!;if(mode=="actor"){user.IsActive=!revoked;PentaRequire((await users.UpdateAsync(user)).Succeeded,"Actor mutation failed.");}else PentaRequire((revoked?await users.RemoveFromRoleAsync(user,"Owner"):await users.AddToRoleAsync(user,"Owner")).Succeeded,"Role mutation failed."); }
            else { var row=await db.Academies.SingleAsync(x=>x.Id==tenant.Id);if(mode=="tenant")row.IsActive=!revoked;else row.EnabledModulesJson=JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional").Where(x=>!revoked||x!="Finance"));await db.SaveChangesAsync(); } }
        async Task Witness(bool passed,Exception? error=null) { var file=Path.Combine(manifest.Root,"native-task-security.json");var bytes=JsonSerializer.SerializeToUtf8Bytes(new { passed,checks,failedCheck=passed?null:current,failureType=error?.GetType().Name,plannerCalls=observer.Calls,source,runId=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),synthetic=true });await PublishNativeWitnessAsync(file,bytes);var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var end=DateTime.UtcNow.AddSeconds(15);while(!File.Exists(file+".ack")&&DateTime.UtcNow<end)await Task.Delay(50);PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Native task witness not retained before cleanup."); }
        MiniSessionView session=null!;PentaTaskTurnReceipt turn=null!;PentaTaskStudentView op=null!;string path="",operation="";var money=await Money();
        const string prompt="Create new student Rohit Desai, date of birth 2000-02-03, student number QA-D119. No batch or enrollment is requested.";
        PentaTaskStudentDecision Decision(string? intent=null)=>new(op.Revision,op.PayloadHash,op.ApprovalId,intent);
        try {
            // Additional acceptance packet; the original 19-case baseline below
            // remains intact and is not replayed to inflate new coverage.
            if (Environment.GetEnvironmentVariable("QA_NATIVE_TASK_CONTEXT") == "1")
            {
                foreach (var mode in new[] { "tenant", "role", "module" })
                    await Step(mode + " revoked after actual interpretation refuses completion", async () =>
                    {
                        var pending = await Value<MiniSessionView>("POST", root, null, HttpStatusCode.Created);
                        var target = root + "/" + pending.ConversationId;
                        var input = new PentaTaskTurnInput(Guid.NewGuid(), 0, prompt);
                        var context = await Db(db => db.PentaMiniSessions.Where(x => x.Id == pending.ConversationId).Select(x => x.ProtectedState).SingleAsync());
                        observer.Completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
                        observer.Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
                        var posting = Send("POST", target + "/turns", input);
                        try
                        {
                            await observer.Completed.Task.WaitAsync(TimeSpan.FromSeconds(130));
                            await Mutate(mode, true); observer.Release.TrySetResult(true);
                            using var response = await posting;
                            RequireFinanceStatus(response, HttpStatusCode.Forbidden, "in-flight context revocation");
                            PentaRequire(await Db(async db => {
                                var row = await db.PentaMiniSessions.SingleAsync(x => x.Id == pending.ConversationId);
                                var saved = await db.PentaMiniTurns.SingleAsync(x => x.SessionId == pending.ConversationId && x.RequestId == input.RequestId);
                                return row.Version == 0 && row.PendingRequestId == input.RequestId && row.ProtectedState == context && saved.ProtectedReceipt is null;
                            }), "In-flight revoked completion stored a plan or receipt.");
                        }
                        finally
                        {
                            observer.Release.TrySetResult(true); await posting;
                            observer.Completed = null; observer.Release = null; await Mutate(mode, false);
                        }
                    });

                var texts = new[] {
                    "Create new student Priya Menon, date of birth 2001-04-05, student number QA-D121-A. Do not create a batch or enrollment.",
                    "Create new student Kabir Shah, date of birth 2002-06-07, student number QA-D121-B. Do not create a batch or enrollment." };
                var firstNames = new[] { "Priya", "Kabir" }; var surnames = new[] { "Menon", "Shah" };
                var sessions = new MiniSessionView[2]; var inputs = new PentaTaskTurnInput[2];
                void ExactPerson(JsonElement tasks, int n)
                {
                    PentaRequire(tasks.GetArrayLength() == 1 && tasks[0].GetProperty("tool_key").GetString() == PentaOnboardingFields.Tool, "Concurrent request returned unrelated goals.");
                    var fields = tasks[0].GetProperty("fields");
                    PentaRequire(fields.GetProperty("StudentFirstName").GetProperty("value").GetString() == firstNames[n] &&
                        fields.GetProperty("StudentLastName").GetProperty("value").GetString() == surnames[n] &&
                        fields.GetProperty("StudentNumber").GetProperty("value").GetString() == "QA-D121-" + (n == 0 ? "A" : "B"), "Concurrent conversation mixed another person's fields.");
                }
                await Step("two actual concurrent conversations keep their own person and request", async () =>
                {
                    for (var n = 0; n < 2; n++) { sessions[n] = await Value<MiniSessionView>("POST", root, null, HttpStatusCode.Created); inputs[n] = new(Guid.NewGuid(), 0, texts[n]); }
                    var replies = await Task.WhenAll(Enumerable.Range(0, 2).Select(n => Value<PentaTaskTurnReceipt>("POST", root + "/" + sessions[n].ConversationId + "/turns", inputs[n], HttpStatusCode.Created)));
                    for (var n = 0; n < 2; n++) { PentaRequire(replies[n].ConversationId == sessions[n].ConversationId && replies[n].RequestId == inputs[n].RequestId, "Concurrent receipt linked another request."); ExactPerson(replies[n].Tasks, n); }
                });
                await Step("GET-only histories retain independent prompts and typed plans", async () =>
                {
                    var calls = observer.Calls;
                    for (var n = 0; n < 2; n++)
                    {
                        var value = await Value<JsonElement>("GET", root + "/" + sessions[n].ConversationId, null, HttpStatusCode.OK);
                        var history = value.GetProperty("turns");
                        PentaRequire(history.GetArrayLength() == 1 && history[0].GetProperty("inputText").GetString() == texts[n], "Recovered conversation mixed another prompt.");
                        ExactPerson(value.GetProperty("currentTasks"), n);
                    }
                    PentaRequire(observer.Calls == calls, "GET recovery redispatched the model.");
                });
                await Step("caller authority fields are rejected before model or state access", async () =>
                    await Refuse("POST", root + "/" + sessions[0].ConversationId + "/turns", new {
                        requestId = Guid.NewGuid(), expectedVersion = 1, text = "Create a student", academyId = foreignTenant.Id, roles = new[] { "Owner" }
                    }, HttpStatusCode.BadRequest));
                await Step("interpretation and revoked turns never mutate domain or financial rows", async () =>
                    PentaRequire(await Money() == money && await Db(db => db.Students.CountAsync()) == 1 &&
                        await Db(db => db.Guardians.CountAsync()) == 0 && await Db(db => db.Enrollments.CountAsync()) == 0 &&
                        await Db(db => db.Batches.CountAsync()) == 0, "Context acceptance changed domain or finance rows."));
                PentaRequire(checks.Count == 7 && observer.Calls == 5, "Native task context case/call coverage incomplete.");
                await Witness(true); Console.WriteLine("PENTA ACTUAL TASK CONTEXT 7/7 PASS; five actual planner calls; in-flight revocation and concurrent isolation.");
                return;
            }
            await Step("actual model and source produce one typed intake",async()=>{session=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);path=root+"/"+session.ConversationId;turn=await Value<PentaTaskTurnReceipt>("POST",path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),0,prompt),HttpStatusCode.Created);PentaRequire(turn.Kind=="DRAFT"&&turn.Tasks.GetArrayLength()==1&&turn.Tasks[0].GetProperty("tool_key").GetString()==PentaOnboardingFields.Tool,"Actual model returned unrelated plan.");operation=path+"/students/"+Guid.NewGuid();});
            await Step("other actor and tenant cannot recover actual model plan",async()=>{await Refuse("GET",path,null,HttpStatusCode.NotFound,otherBearer);await Refuse("GET",path,null,HttpStatusCode.Forbidden,foreignBearer);});
            foreach(var mode in new[]{"actor","tenant","role","module"})await Step(mode+" preflight blocks model and retrieval",async()=>{try{await Mutate(mode,true);await Refuse("POST",path+"/turns",new PentaTaskTurnInput(Guid.NewGuid(),1,prompt),HttpStatusCode.Forbidden);await Refuse("GET",path,null,HttpStatusCode.Forbidden);}finally{await Mutate(mode,false);}});
            var preparation=new PentaTaskStudentPreparation(1,turn.Tasks[0].GetProperty("id").GetString()!);
            await Step("mandatory prepare audit rollback",async()=>{try{fault.Action="PentaTaskStudentPrepared";await Refuse("POST",operation+"/prepare",preparation,HttpStatusCode.ServiceUnavailable);}finally{fault.Action=null;}});
            op=await Value<PentaTaskStudentView>("POST",operation+"/prepare",preparation,HttpStatusCode.Created);
            await Step("mandatory approve audit rollback",async()=>{try{fault.Action="PentaTaskStudentApproved";await Refuse("POST",operation+"/approve",Decision("CreateStudentAndOptionalGuardianWithoutAccounts"),HttpStatusCode.ServiceUnavailable);}finally{fault.Action=null;}});
            op=await Value<PentaTaskStudentView>("POST",operation+"/approve",Decision("CreateStudentAndOptionalGuardianWithoutAccounts"),HttpStatusCode.OK);
            await Step("mandatory execution audit rolls back student and receipt",async()=>{try{fault.Action="PentaTaskStudentCreated";await Refuse("POST",operation+"/execute",Decision(),HttpStatusCode.ServiceUnavailable);}finally{fault.Action=null;}});
            foreach(var mode in new[]{"actor","tenant","role","module"})await Step(mode+" revocation after approval prevents saving",async()=>{try{await Mutate(mode,true);await Refuse("POST",operation+"/execute",Decision(),HttpStatusCode.Forbidden);}finally{await Mutate(mode,false);}});
            await Step("mandatory operation GET audit fails closed",async()=>{try{fault.Action="PentaTaskStudentRecovered";await Refuse("GET",operation,null,HttpStatusCode.ServiceUnavailable);}finally{fault.Action=null;}});
            await Step("restored authority commits exactly one reviewed student",async()=>{op=await Value<PentaTaskStudentView>("POST",operation+"/execute",Decision(),HttpStatusCode.Created);PentaRequire(op.Receipt is not null&&await Db(db=>db.Students.CountAsync(x=>x.AcademyId==tenant.Id&&x.StudentNumber=="QA-D119"))==1,"Restored execution did not commit exactly once.");});
            await Step("GET-only receipt recovery does not dispatch model",async()=>{var calls=observer.Calls;var receipt=op.Receipt;op=await Value<PentaTaskStudentView>("GET",operation,null,HttpStatusCode.OK);PentaRequire(op.Receipt==receipt&&observer.Calls==calls,"GET changed receipt or repeated model.");});
            foreach(var mode in new[]{"actor","audit"})await Step(mode+" after actual interpretation refuses completion",async()=>{
                var pending=await Value<MiniSessionView>("POST",root,null,HttpStatusCode.Created);var target=root+"/"+pending.ConversationId;var input=new PentaTaskTurnInput(Guid.NewGuid(),0,prompt);var context=await Db(db=>db.PentaMiniSessions.Where(x=>x.Id==pending.ConversationId).Select(x=>x.ProtectedState).SingleAsync());observer.Completed=new(TaskCreationOptions.RunContinuationsAsynchronously);observer.Release=new(TaskCreationOptions.RunContinuationsAsynchronously);var posting=Send("POST",target+"/turns",input);
                try{await observer.Completed.Task.WaitAsync(TimeSpan.FromSeconds(130));await Refuse("POST",target+"/turns",input,HttpStatusCode.Conflict);await Refuse("GET",target+"/turns/"+input.RequestId,null,HttpStatusCode.Conflict);if(mode=="audit")fault.Action="PentaTaskDRAFT";else await Mutate(mode,true);observer.Release.TrySetResult(true);using var r=await posting;RequireFinanceStatus(r,mode=="audit"?HttpStatusCode.ServiceUnavailable:HttpStatusCode.Forbidden,"native task completion guard");PentaRequire(await Db(async db=>{var row=await db.PentaMiniSessions.SingleAsync(x=>x.Id==pending.ConversationId);var saved=await db.PentaMiniTurns.SingleAsync(x=>x.SessionId==pending.ConversationId&&x.RequestId==input.RequestId);return row.Version==0&&row.PendingRequestId==input.RequestId&&row.ProtectedState==context&&saved.ProtectedReceipt is null;}),"Denied completion stored a plan or receipt.");}
                finally{fault.Action=null;observer.Release.TrySetResult(true);await posting;observer.Completed=null;observer.Release=null;if(mode!="audit")await Mutate(mode,false);}
            });
            await Step("only approved domain row and unchanged reconciled ledger",async()=>PentaRequire(await Money()==money&&await Db(db=>db.Students.CountAsync())==2&&await Db(db=>db.Guardians.CountAsync())==0&&await Db(db=>db.Enrollments.CountAsync())==0&&await Db(db=>db.Batches.CountAsync())==0,"Unexpected domain or finance effect."));
            PentaRequire(checks.Count==19&&observer.Calls==3,"Native task security case/call coverage incomplete.");await Witness(true);Console.WriteLine("PENTA ACTUAL TASK SECURITY 19/19 PASS; three actual planner calls; Identity SQL audit rollback and revocation.");
        }catch(Exception error){await Witness(false,error);throw;}finally{fault.Action=null;observer.Release?.TrySetResult(true);}
    }
}
