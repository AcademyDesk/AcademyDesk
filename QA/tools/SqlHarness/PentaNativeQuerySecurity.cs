using System.Net;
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
    // Transparent test barrier AFTER the actual production HTTP planner returns.
    // Never returns synthetic plans, edits a result or authorizes a domain read.
    private sealed class NativeQueryObserver : IPentaQueryPlanner
    {
        internal IPentaQueryPlanner Inner = null!;
        internal int Calls;
        internal string ExpectedSource = "";
        internal TaskCompletionSource<bool>? Completed, Release;
        public Task<bool> ReadyAsync(CancellationToken token) => Inner.ReadyAsync(token);
        public async Task<PentaQueryPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            Interlocked.Increment(ref Calls);
            var result = await Inner.PlanAsync(request, token);
            PentaRequire(result.Plan is { Entity: "teacher", Kind: "search" } && result.QuerySourceSha256 == ExpectedSource &&
                result.Runtime is not null, "Actual native planner source/teacher interpretation failed.");
            Completed?.TrySetResult(true);
            if (Release is { } release) await release.Task.WaitAsync(token);
            return result;
        }
    }

    private sealed class NativeQueryAuditFault : SaveChangesInterceptor
    {
        internal bool Enabled;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
            InterceptionResult<int> result, CancellationToken token = default)
        {
            if (Enabled && data.Context?.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added &&
                x.Entity.Action.StartsWith("PentaQuery", StringComparison.Ordinal)) == true)
                throw new InvalidOperationException("Synthetic mandatory query audit failure.");
            return base.SavingChangesAsync(data, result, token);
        }
    }

    private static async Task VerifyNativeQuerySecurityAsync(QaRunManifest manifest)
    {
        var url = Environment.GetEnvironmentVariable("QA_DEMO_QUERY_URL");
        var source = Environment.GetEnvironmentVariable("QA_EXPECT_QUERY_SOURCE") ?? "";
        PentaRequire(Uri.TryCreate(url, UriKind.Absolute, out var endpoint) && endpoint.Scheme == "http" &&
            endpoint.Host == "127.0.0.1" && endpoint.AbsolutePath == "/" && endpoint.UserInfo == "" && endpoint.Query == "" && endpoint.Fragment == "" &&
            Regex.IsMatch(source, "^[0-9a-f]{64}$"), "Native security requires a source-bound loopback provider.");
        PentaRequire(typeof(PentaQueryPlanner).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is null,
            "Source-only native build unexpectedly contains the unrelated local DTO.");
        var observer = new NativeQueryObserver { ExpectedSource = source }; var fault = new NativeQueryAuditFault();
        using var factory = new QaApiFactory(manifest, new Dictionary<string, string?> {
            ["Penta:Enabled"] = "true", ["Penta:Queries:Enabled"] = "true", ["Penta:Queries:BaseUrl"] = url },
            isolatedQueryPlanner: observer, isolatedDomainInterceptor: fault);
        using var client = factory.CreateClient(); client.Timeout = TimeSpan.FromSeconds(150);
        using var nativeHttp = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(140) };
        observer.Inner = new PentaQueryPlanner(nativeHttp, factory.Services.GetRequiredService<IConfiguration>(), factory.Services.GetRequiredService<IHostEnvironment>());
        PentaRequire(factory.PreflightPassed, "Native security missed owned SQL guard.");
        var tenant = new Academy { Name = "Synthetic native-security school", EnabledModulesJson = JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional")) };
        var teacher = new Teacher { AcademyId = tenant.Id, FirstName = "Synthetic", LastName = "Faculty", Specialties = "Mathematics" };
        var student = new Student { AcademyId = tenant.Id, FirstName = "Synthetic", LastName = "Learner" };
        var invoice = new Invoice { AcademyId = tenant.Id, StudentId = student.Id, InvoiceNumber = "NATIVE-SECURITY", TotalAmount = 1000m, Currency = "INR" };
        var actor = new ApplicationUser { UserName = "native-owner@example.invalid", Email = "native-owner@example.invalid", EmailConfirmed = true, AcademyId = tenant.Id, IsActive = true };
        var password = "Local!9" + Guid.NewGuid().ToString("N");
        await using (var s = factory.Services.CreateAsyncScope()) {
            var db = s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>(); db.AddRange(tenant, teacher, student, invoice,
                new Payment { AcademyId = tenant.Id, InvoiceId = invoice.Id, Amount = 600m, Currency = "INR", Status = "Reconciled" }); await db.SaveChangesAsync();
            var roles = s.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            if (!await roles.RoleExistsAsync("Owner")) PentaRequire((await roles.CreateAsync(new ApplicationRole { Name = "Owner", IsSystemRole = true })).Succeeded, "Role setup failed.");
            var users = s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            PentaRequire((await users.CreateAsync(actor, password)).Succeeded && (await users.AddToRoleAsync(actor, "Owner")).Succeeded, "Native Identity setup failed.");
        }
        var rows = new List<object>(); string? current = null; var file = Path.Combine(manifest.Root, "native-query-security.json");
        async Task WriteWitness(object value) {
            await File.WriteAllTextAsync(file+".tmp",JsonSerializer.Serialize(value));File.Move(file+".tmp",file,true);
            var digest=Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(file)));
            var end=DateTime.UtcNow.AddSeconds(10);var ack=file+".ack";
            while(DateTime.UtcNow<end){if(File.Exists(ack)&&await File.ReadAllTextAsync(ack)==digest)return;await Task.Delay(50);}
            throw new InvalidOperationException("Native security evidence was not acknowledged before cleanup.");
        }
        var root = $"/api/academies/{tenant.Id:D}/penta/queries"; MiniSessionView baseline = null!; PentaQueryTurnReceipt receipt = null!;
        async Task Step(string id, Func<Task> body) { current = id; var start = DateTime.UtcNow; try { await body().WaitAsync(TimeSpan.FromSeconds(125)); }
            catch { client.CancelPendingRequests();observer.Release?.TrySetResult(true);throw; }
            rows.Add(new { id, passed = true, milliseconds = (DateTime.UtcNow-start).TotalMilliseconds }); }
        async Task<MiniSessionView> Create() { using var r = await client.PostAsync(root+"/conversations", null); RequireFinanceStatus(r,HttpStatusCode.Created,"native security create");return (await r.Content.ReadFromJsonAsync<MiniSessionView>())!; }
        string Turns(MiniSessionView session) => root+$"/conversations/{session.ConversationId:D}/turns";
        async Task Mutate(string mode, bool revoked) {
            await using var s = factory.Services.CreateAsyncScope(); var db = s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();var users = s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            if(mode is "actor" or "role") { var user=(await users.FindByIdAsync(actor.Id.ToString()))!;
                if(mode=="actor") { user.IsActive=!revoked; PentaRequire((await users.UpdateAsync(user)).Succeeded,"Actor mutation failed."); }
                else PentaRequire((revoked?await users.RemoveFromRoleAsync(user,"Owner"):await users.AddToRoleAsync(user,"Owner")).Succeeded,"Role mutation failed."); }
            else { var academy=await db.Academies.SingleAsync(x=>x.Id==tenant.Id);if(mode=="tenant")academy.IsActive=!revoked;
                else academy.EnabledModulesJson=JsonSerializer.Serialize(SubscriptionPlanCatalog.ModulesFor("Professional").Where(x=>!revoked||x!="Finance"));await db.SaveChangesAsync(); }
        }
        async Task<string> Snapshot() { await using var s=factory.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();return JsonSerializer.Serialize(new {
            teachers=await db.Teachers.CountAsync(),students=await db.Students.CountAsync(),invoice=await db.Invoices.OrderBy(x=>x.Id).Select(x=>new{x.Id,x.TotalAmount,x.Currency}).ToArrayAsync(),payments=await db.Payments.OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Amount,x.Currency,x.Status}).ToArrayAsync() }); }
        async Task<string> StoredContext(MiniSessionView session) { await using var s=factory.Services.CreateAsyncScope();return (await s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>().PentaMiniSessions.SingleAsync(x=>x.Id==session.ConversationId)).ProtectedState; }
        async Task<int> RecoveryAudits() { await using var s=factory.Services.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>().AuditLogs.CountAsync(x=>x.EntityId==baseline.ConversationId&&x.Action=="PentaQueryRecovered"); }
        async Task AssertUncommitted(MiniSessionView session,PentaTaskTurnInput input,string context) { await using var s=factory.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            var row=await db.PentaMiniSessions.SingleAsync(x=>x.Id==session.ConversationId);var turn=await db.PentaMiniTurns.SingleAsync(x=>x.SessionId==session.ConversationId&&x.RequestId==input.RequestId);
            PentaRequire(row.Version==0&&row.PendingRequestId==input.RequestId&&turn.ProtectedReceipt is null&&row.ProtectedState==context,"Denied/unaudited result committed state or receipt."); }
        var before = await Snapshot();
        try {
            await Step("identity-source",async()=>{
                client.DefaultRequestHeaders.Authorization=new("Bearer",await LoginAsync(client,actor.Email!,password));baseline=await Create();
                using var r=await client.PostAsJsonAsync(Turns(baseline),new PentaTaskTurnInput(Guid.NewGuid(),0,"Show teachers"));RequireFinanceStatus(r,HttpStatusCode.Created,"actual native baseline");receipt=(await r.Content.ReadFromJsonAsync<PentaQueryTurnReceipt>())!;
                PentaRequire(receipt is {Kind:"RESULT"}&&receipt.Result?.Records.Single().Id==teacher.Id,"Native result does not match source teacher."); });
            await Step("encrypted-receipt-recovery",async()=>{ var calls=observer.Calls;using var r=await client.GetAsync(Turns(baseline)+$"/{receipt.RequestId:D}");RequireFinanceStatus(r,HttpStatusCode.OK,"native recovery");
                PentaRequire(JsonSerializer.Serialize(await r.Content.ReadFromJsonAsync<PentaQueryTurnReceipt>())==JsonSerializer.Serialize(receipt)&&observer.Calls==calls,"Recovery changed receipt or redispatched.");
                await using var s=factory.Services.CreateAsyncScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();var turn=await db.PentaMiniTurns.SingleAsync(x=>x.RequestId==receipt.RequestId);
                PentaRequire(turn.ProtectedReceipt is {Length:>0}&&!turn.ProtectedReceipt.Contains("Synthetic")&&!turn.ProtectedReceipt.Contains("RESULT")&&
                    await db.AuditLogs.AnyAsync(x=>x.Action=="PentaQueryRESULT"&&x.MetadataJson!=null&&x.MetadataJson.Contains(source)),"Encrypted/source-audited receipt missing."); });
            foreach(var mode in new[]{"actor","tenant","role","module"}) await Step(mode+"-preflight",async()=>{var calls=observer.Calls;
                try{await Mutate(mode,true);using var post=await client.PostAsJsonAsync(Turns(baseline),new PentaTaskTurnInput(Guid.NewGuid(),1,"Show teachers"));RequireFinanceStatus(post,HttpStatusCode.Forbidden,"revoked request");using var get=await client.GetAsync(Turns(baseline)+$"/{receipt.RequestId:D}");RequireFinanceStatus(get,HttpStatusCode.Forbidden,"revoked receipt");PentaRequire(observer.Calls==calls,"Revocation dispatched a model.");}
                finally{await Mutate(mode,false);} });
            foreach(var mode in new[]{"actor","tenant","role","module","audit"}) await Step(mode+"-inflight",async()=>{
                var session=await Create();var context=await StoredContext(session);var input=new PentaTaskTurnInput(Guid.NewGuid(),0,"Show teachers");observer.Completed=new(TaskCreationOptions.RunContinuationsAsynchronously);observer.Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
                var posting=client.PostAsJsonAsync(Turns(session),input);
                try{await observer.Completed.Task.WaitAsync(TimeSpan.FromSeconds(135));var calls=observer.Calls;
                    using(var duplicate=await client.PostAsJsonAsync(Turns(session),input))RequireFinanceStatus(duplicate,HttpStatusCode.Conflict,"pending duplicate");
                    using(var recover=await client.GetAsync(Turns(session)+$"/{input.RequestId:D}"))RequireFinanceStatus(recover,HttpStatusCode.Conflict,"pending recovery");PentaRequire(observer.Calls==calls,"Pending request repeated actual inference.");
                    if(mode=="audit")fault.Enabled=true;else await Mutate(mode,true);observer.Release.TrySetResult(true);using var response=await posting;
                    RequireFinanceStatus(response,mode=="audit"?HttpStatusCode.ServiceUnavailable:HttpStatusCode.Forbidden,"native final authority/audit");await AssertUncommitted(session,input,context);
                }finally{fault.Enabled=false;observer.Release.TrySetResult(true);await posting;observer.Completed=null;observer.Release=null;if(mode!="audit")await Mutate(mode,false);} });
            await Step("audited-get-failure",async()=>{var calls=observer.Calls;var audits=await RecoveryAudits();try{fault.Enabled=true;using var r=await client.GetAsync(Turns(baseline)+$"/{receipt.RequestId:D}");RequireFinanceStatus(r,HttpStatusCode.ServiceUnavailable,"mandatory recovery audit");PentaRequire(observer.Calls==calls&&await RecoveryAudits()==audits,"Audited GET failure dispatched model or committed audit.");}finally{fault.Enabled=false;}
                using var restored=await client.GetAsync(Turns(baseline)+$"/{receipt.RequestId:D}");RequireFinanceStatus(restored,HttpStatusCode.OK,"audit restoration recovery");PentaRequire(observer.Calls==calls&&await RecoveryAudits()==audits+1&&JsonSerializer.Serialize(await restored.Content.ReadFromJsonAsync<PentaQueryTurnReceipt>())==JsonSerializer.Serialize(receipt),"Audit restoration repeated inference or changed receipt."); });
            await Step("domain-ledger-unchanged",async()=>PentaRequire(await Snapshot()==before,"Security checks changed domain or money records."));
            PentaRequire(rows.Count==13&&observer.Calls==6,"Native security coverage/model-call count incomplete.");
            await WriteWitness(new{passed=true,checks=rows,plannerCalls=observer.Calls,source,runId=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),synthetic=true,sourceOnlyApi=true});
            Console.WriteLine("PENTA ACTUAL NATIVE SECURITY 13/13 PASS; real planner/Identity/SQL, no synthetic interpretation.");
        }catch(Exception ex){await WriteWitness(new{passed=false,checks=rows,failedCheck=current,failureType=ex.GetType().Name,plannerCalls=observer.Calls,source,runId=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),synthetic=true,sourceOnlyApi=true});throw;}
        finally{fault.Enabled=false;observer.Release?.TrySetResult(true);}
    }
}
