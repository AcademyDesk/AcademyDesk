using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // QA witness only; wraps the actual private transport without repairing replies.
    private sealed class NativeInteractivePortal : IPentaPortalQuestionPlanner
    {
        internal IPentaPortalQuestionPlanner Inner=null!; internal string Source=""; internal int Calls, Verified;
        public async Task<PentaPortalQuestionOutcome> InterpretAsync(Guid request,string text,string? previous,CancellationToken token) {
            Calls++;var result=await Inner.InterpretAsync(request,text,previous,token);
            if(result.Plan is not null) { PentaRequire(result.Runtime is not null&&result.Source==Source&&result.Prompt?.Length==64,"Portal current-source acknowledgement failed.");Verified++; }
            return result;
        }
    }
    private static async Task SeedInteractivePortalAsync(QaApiFactory factory,Guid academy,Guid guardian,Guid learner,Guid sibling,Guid batch,Guid siblingBatch,DateTime due)
    {
        using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var invoice=new Invoice {AcademyId=academy,StudentId=learner,InvoiceNumber="PORTAL-DEMO-EXACT",TotalAmount=1000m,AdjustedAmount=200m,Currency="USD",DueDate=DateOnly.FromDateTime(due)};
        db.AddRange(invoice,new Payment {AcademyId=academy,InvoiceId=invoice.Id,Amount=100m,Currency="USD",Status="Completed"},
            new Payment {AcademyId=academy,InvoiceId=invoice.Id,Amount=250m,Currency="USD",Status="Reconciled"},
            new StudentGuardian {AcademyId=academy,StudentId=sibling,GuardianId=guardian,CanAccessPortal=true,CanViewFinance=false},
            new Assignment {AcademyId=academy,BatchId=batch,Title="Portal piano practice",IsPublished=true,DueAtUtc=due},
            new Assignment {AcademyId=academy,BatchId=siblingBatch,Title="Portal guitar practice",IsPublished=true,DueAtUtc=due},
            new Assignment {AcademyId=academy,BatchId=batch,Title="Unpublished private practice",IsPublished=false,DueAtUtc=due});
        await db.SaveChangesAsync();
    }
    private static async Task<string> PortalDemoFingerprint(QaApiFactory factory)
    {
        using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            learners=await db.Students.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            enrollments=await db.Enrollments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            links=await db.StudentGuardians.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            classes=await db.ClassSessions.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            work=await db.Assignments.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            money=await TaskDemoFingerprint(factory) })));
    }
    private static async Task VerifyInteractivePortalAsync(QaApiFactory factory,QaRunManifest manifest,Guid academy,string baseline,NativeInteractivePortal observer)
    {
        using var input=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(manifest.Root,"task-demo-browser.json")));
        var witness=input.RootElement;var checks=new List<string>();
        void Check(bool pass,string label){PentaRequire(pass,"Portal live native: "+label);checks.Add(label);Console.WriteLine("PASS: PORTALLIVE "+label);}
        Check(witness.GetProperty("passed").GetBoolean()&&witness.GetProperty("cases").GetArrayLength()==15,"fifteen actual model browser outcomes");
        Check(await PortalDemoFingerprint(factory)==baseline,"learner enrollment guardian link class work and exact money rows unchanged");
        Check(observer.Calls==12&&observer.Verified==11,"eleven verified source-bound interpretations and one genuine provider outage");
        using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaPortalQuestionRequested")==12,"twelve current-authority requested audits");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaPortalQuestionInterpreted")==11,"outage creates no successful interpreted audit");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaPortalFeesRead")==1,"only the permitted exact fee read was dispatched");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaPortalDueWorkRead")==2,"student and selected sibling due work use existing protected reads");
        Check(await db.PentaOnboardingDrafts.CountAsync()==0&&await db.PentaMiniTurns.CountAsync()==0,"read interpretation creates no action drafts or fabricated durable turns");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{run=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),passed=true,source=observer.Source,checks});
        var file=Path.Combine(manifest.Root,"task-demo-native.json");await PublishNativeWitnessAsync(file,bytes);
        var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var until=DateTime.UtcNow.AddSeconds(15);
        while(!File.Exists(file+".ack")&&DateTime.UtcNow<until)await Task.Delay(100);
        PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Portal native exact-byte acknowledgement missing.");
        Console.WriteLine("PASS: PORTALLIVE NATIVE 8/8; actual model browser Identity SQL chain; evidence acknowledged.");
    }
}
