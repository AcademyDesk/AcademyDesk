using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Scripted interpretation for native authority/fault tests; not model-quality evidence.
    private sealed class PortalQuestionProbeState
    {
        internal int Calls;
        internal PentaPortalQuestionPlan? Plan = new("read", "next-class", null, false);
        internal Func<Task>? During;
    }
    private sealed class PortalQuestionProbe(PortalQuestionProbeState state, AcademyDeskDbContext db, IdentityDbContext identity) : IPentaPortalQuestionPlanner
    {
        public async Task<PentaPortalQuestionOutcome> InterpretAsync(Guid request, string text, string? previous, CancellationToken token)
        {
            PentaRequire(db.Database.CurrentTransaction is null && identity.Database.CurrentTransaction is null,
                "A SQL transaction was held across model interpretation.");
            state.Calls++; if (state.During is not null) await state.During(); return new(state.Plan);
        }
    }
    private static async Task VerifyPortalQuestionsAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext,Task<T>> work) { using var s=original.Services.CreateScope(); return await work(s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task Identity(Func<IdentityDbContext,Task> work) { using var s=original.Services.CreateScope(); await work(s.ServiceProvider.GetRequiredService<IdentityDbContext>()); }
        var academy=await Db(db=>db.Academies.Where(x=>x.Name=="Synthetic Academy A").Select(x=>x.Id).SingleAsync());
        var f=await SeedBrowserPortalAsync(original,academy);
        var state=new PortalQuestionProbeState(); var checks=0;
        var flags=new Dictionary<string,string?> { ["Penta:Enabled"]="true", ["Penta:PortalReadsEnabled"]="true", ["Penta:PortalConversationEnabled"]="true" };
        using var host=new QaApiFactory(manifest,flags).WithWebHostBuilder(b=>b.ConfigureTestServices(s=>s.AddScoped<IPentaPortalQuestionPlanner>(p=>new PortalQuestionProbe(state,p.GetRequiredService<AcademyDeskDbContext>(),p.GetRequiredService<IdentityDbContext>()))));
        using var client=host.CreateClient();
        var guardian=await LoginAsync(baseClient,BrowserPortalGuardian,"Synthetic!39Ab");
        var student=await LoginAsync(baseClient,BrowserPortalStudent,"Synthetic!39Ab");
        var admin=await LoginAsync(baseClient,"qa-admin-a@example.invalid","Synthetic!39Ab");
        var teacher=await LoginAsync(baseClient,"qa-teacher-a@example.invalid","Synthetic!39Ab");
        const string root="/api/portal/penta";
        void Pass(string label) { checks++; Console.WriteLine("PASS: PORTALQUESTION "+label); }
        object Input(string text="When is my next class?")=>new PentaPortalQuestionInput(Guid.NewGuid(),text);
        async Task<HttpResponseMessage> Send(HttpClient target,string? bearer,string path,object? body=null) {
            using var req=new HttpRequestMessage(body is null?HttpMethod.Get:HttpMethod.Post,root+path);
            if(bearer is not null)req.Headers.Authorization=new("Bearer",bearer);
            if(body is not null)req.Content=JsonContent.Create(body);return await target.SendAsync(req);
        }
        async Task Status(string label,string? bearer,string path,object? body,HttpStatusCode status,bool noModel=false,HttpClient? target=null) {
            var calls=state.Calls; using var r=await Send(target??client,bearer,path,body); RequireFinanceStatus(r,status,label);
            if(noModel)PentaRequire(calls==state.Calls,"Denied request called model."); Pass(label);
        }
        async Task<string> Money()=>await Db(async db=>JsonSerializer.Serialize(new {
            invoices=await db.Invoices.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            payments=await db.Payments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            enrollments=await db.Enrollments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync() }));
        var money=await Money();
        await Status("anonymous interpretation blocked",null,"/interpret",Input(),HttpStatusCode.Unauthorized,true);
        await Status("admin cannot use learner interpreter",admin,"/interpret",Input(),HttpStatusCode.Forbidden,true);
        await Status("teacher cannot use learner interpreter",teacher,"/interpret",Input(),HttpStatusCode.Forbidden,true);
        await Status("invalid prior kind rejected",guardian,"/interpret",new {requestId=Guid.NewGuid(),text="Class?",previousKind="delete"},HttpStatusCode.BadRequest,true);
        await Status("model supplied authority rejected",guardian,"/interpret",new {requestId=Guid.NewGuid(),text="Class?",role="Owner"},HttpStatusCode.BadRequest,true);
        await Status("empty correlation rejected",guardian,"/interpret",new {requestId=Guid.Empty,text="Class?"},HttpStatusCode.BadRequest,true);
        await Status("authenticated read-only readiness",guardian,"/conversation-readiness",null,HttpStatusCode.OK,true);
        foreach(var kind in new[]{"next-class","due-work","outstanding-fees"}) {
            state.Plan=new("read",kind,null,false);
            using var r=await Send(client,guardian,"/interpret",Input());RequireFinanceStatus(r,HttpStatusCode.OK,"portal interpretation");
            PentaRequire(r.Headers.CacheControl?.NoStore==true,"Portal interpretation is cacheable.");
            var v=await r.Content.ReadFromJsonAsync<JsonElement>();
            PentaRequire(v.GetProperty("readKind").GetString()==kind && v.EnumerateObject().Count()==6,"Unexpected interpretation fields.");Pass("bounded interpretation "+kind+" without SQL transaction during I/O");
        }
        using(var r=await Send(client,guardian,"/learners")) {
            RequireFinanceStatus(r,HttpStatusCode.OK,"linked learners");var v=await r.Content.ReadFromJsonAsync<JsonElement>();
            var ids=v.GetProperty("learners").EnumerateArray().Select(x=>x.GetProperty("id").GetGuid()).ToArray();
            PentaRequire(ids.Length==2&&ids.Contains(f.Learner)&&ids.Contains(f.Sibling),"Foreign or hidden learner leaked.");Pass("current guardian list excludes foreign and hidden learners");
        }
        foreach(var kind in new[]{"next-class","due-work","outstanding-fees"}) {
            using var r=await Send(client,student,$"/students/{f.Learner}/{kind}");RequireFinanceStatus(r,HttpStatusCode.OK,"own portal read");
            var v=await r.Content.ReadFromJsonAsync<JsonElement>();var rows=v.GetProperty("rows");
            PentaRequire(rows.GetArrayLength()==1,"Protected fixture rows differ.");
            if(kind=="outstanding-fees")PentaRequire(rows[0].GetProperty("balance").GetString()=="450.00"&&rows[0].GetProperty("currency").GetString()=="USD","Exact collected money changed.");
            if(kind=="due-work")PentaRequire(rows[0].GetProperty("title").GetString()=="PENTA visible practice","Submitted or unpublished work leaked.");
            Pass("protected own "+kind+" current scoped result");
        }
        await Status("foreign tenant learner denied",guardian,$"/students/{f.Foreign}/next-class",null,HttpStatusCode.Forbidden,true);
        await Status("unlinked learner denied",guardian,$"/students/{f.Unlinked}/next-class",null,HttpStatusCode.Forbidden,true);
        await Status("student cannot read sibling",student,$"/students/{f.Sibling}/next-class",null,HttpStatusCode.Forbidden,true);
        await Status("guardian finance subpermission denied",guardian,$"/students/{f.Sibling}/outstanding-fees",null,HttpStatusCode.Forbidden,true);
        async Task Link(bool access,bool academic) { await Db(async db=> {var link=await db.StudentGuardians.SingleAsync(x=>x.GuardianId==f.Guardian&&x.StudentId==f.Learner);link.CanAccessPortal=access;link.CanViewAcademicProgress=academic;await db.SaveChangesAsync();return true;}); }
        await Link(true,false);
        await Status("current academic subpermission denied",guardian,$"/students/{f.Learner}/next-class",null,HttpStatusCode.Forbidden,true);
        await Link(false,true);
        await Status("current guardian link revocation denied",guardian,$"/students/{f.Learner}/outstanding-fees",null,HttpStatusCode.Forbidden,true);
        await Link(true,true);
        state.Plan=new("read","next-class",null,false);
        foreach(var change in new[]{"stamp","active","tenant","profile","membership"}) {
            string? stamp=null;Guid? profile=null;Guid userId=Guid.Empty,roleId=Guid.Empty;
            state.During=()=>Identity(async db=> {
                var user=await db.Users.SingleAsync(x=>x.Email==BrowserPortalGuardian);userId=user.Id;stamp=user.SecurityStamp;profile=user.GuardianId;
                switch(change) {case "stamp":user.SecurityStamp=Guid.NewGuid().ToString("N");break;case "active":user.IsActive=false;break;
                    case "tenant":user.AcademyId=Guid.NewGuid();break;case "profile":user.GuardianId=null;break;
                    case "membership":var member=await db.UserRoles.SingleAsync(x=>x.UserId==user.Id);roleId=member.RoleId;db.UserRoles.Remove(member);break;}
                await db.SaveChangesAsync();
            });
            await Status("authority rechecked after inference "+change,guardian,"/interpret",Input(),HttpStatusCode.Forbidden);
            state.During=null;
            await Identity(async db=> {var user=await db.Users.SingleAsync(x=>x.Id==userId);user.IsActive=true;user.AcademyId=academy;user.GuardianId=profile;user.SecurityStamp=stamp;
                if(change=="membership")db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>{UserId=userId,RoleId=roleId});await db.SaveChangesAsync();});
        }
        foreach(var action in new[]{"PentaPortalQuestionRequested","PentaPortalQuestionInterpreted"}) {
            using var faultHost=new QaApiFactory(manifest,flags,isolatedDomainInterceptor:new EnrollmentSharedAuditFault(action)).WithWebHostBuilder(b=>b.ConfigureTestServices(s=>s.AddScoped<IPentaPortalQuestionPlanner>(p=>new PortalQuestionProbe(state,p.GetRequiredService<AcademyDeskDbContext>(),p.GetRequiredService<IdentityDbContext>()))));
            using var faultClient=faultHost.CreateClient();var before=await Db(db=>db.AuditLogs.CountAsync(x=>x.Action==action));
            await Status("mandatory audit failure blocks "+action,guardian,"/interpret",Input(),HttpStatusCode.ServiceUnavailable,action.EndsWith("Requested"),faultClient);
            PentaRequire(before==await Db(db=>db.AuditLogs.CountAsync(x=>x.Action==action)),"Failed audit committed.");
        }
        state.Plan=new("read","teachers",null,false);await Status("malformed model read withheld",guardian,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        state.Plan=new("read","outstanding-fees",null,false);await Status("omitted explicit learner never defaults to another record",student,"/interpret",Input("Show fees for Hidden Penta Learner."),HttpStatusCode.ServiceUnavailable);
        state.Plan=null;await Status("AI down returns explicit unavailable",guardian,"/interpret",Input(),HttpStatusCode.ServiceUnavailable);
        using(var disabled=new QaApiFactory(manifest,new Dictionary<string,string?> { ["Penta:Enabled"]="true",["Penta:PortalReadsEnabled"]="true" }))
        using(var disabledClient=disabled.CreateClient())await Status("conversation flag default off",guardian,"/interpret",Input(),HttpStatusCode.NotFound,true,disabledClient);
        PentaRequire(money==await Money(),"Portal interpretation changed ledger/enrollment state.");Pass("all ledger and enrollment rows unchanged");
        PentaRequire(checks==32,"Portal native acceptance coverage is incomplete.");
        Console.WriteLine($"PASS: PORTALQUESTION REGRESSION {checks} passed; real Identity disposable SQL; scripted interpretation only.");
    }
}
