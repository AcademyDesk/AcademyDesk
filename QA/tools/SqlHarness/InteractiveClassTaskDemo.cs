using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task VerifyClassTaskDemo(QaApiFactory factory,QaRunManifest manifest,Guid academy,Guid batch,Guid teacher,string ledger)
    {
        using var input=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(manifest.Root,"task-demo-browser.json")));
        var witness=input.RootElement;PentaRequire(witness.GetProperty("passed").GetBoolean()&&witness.GetProperty("cases").GetArrayLength()==21,"Complete live class browser witness required.");
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var checks=new List<string>();void Check(bool pass,string label){PentaRequire(pass,"Class live native: "+label);checks.Add(label);Console.WriteLine("PASS: CLASSLIVE "+label);}
        var classId=witness.GetProperty("classId").GetGuid();var row=await db.ClassSessions.AsNoTracking().SingleAsync(x=>x.Id==classId&&x.AcademyId==academy);
        Check(row.BatchId==batch,"new class and scoped batch identity match actual receipt");
        Check(row.StartUtc==witness.GetProperty("movedStartUtc").GetDateTime()&&row.EndUtc==row.StartUtc.AddHours(1),"rescheduled UTC times exactly match explicit prompt");
        Check(row.DeliveryMode=="Hybrid"&&row.RoomName=="https://meet.example.invalid/penta-moved","hybrid stores meeting link and clears old location");
        var batchRow=await db.Batches.AsNoTracking().SingleAsync(x=>x.Id==batch&&x.AcademyId==academy);
        Check(row.TeacherId==teacher&&row.BranchId==batchRow.BranchId,"rescheduling retains verified teacher branch and batch");
        Check(await db.ClassSessions.CountAsync(x=>x.AcademyId==academy)==5,"only one class added and rescheduling did not duplicate it");
        var drafts=await db.PentaOnboardingDrafts.AsNoTracking().Where(x=>x.AcademyId==academy&&x.Status=="TaskClassSucceeded").ToArrayAsync();
        Check(drafts.Length==2&&drafts.Select(x=>x.SessionId).Distinct().Count()==2,"two approved operations in their own actual conversations");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaTaskClassSessionSaved"&&x.ActorUserId!=null)==2,"two attributed mandatory class completion audits");
        var bodies=drafts.Select(x=>JsonDocument.Parse(scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector(
            "academy.task-class-session.v1",x.Id.ToString("D"),x.AcademyId.ToString("D"),x.ActorUserId.ToString("D"),x.SessionId.ToString("D"),
            FormattableString.Invariant($"{x.ContextVersion}:{x.Revision}:{x.Status}:{x.ExpiresAtUtc.Ticks}")).Unprotect(x.ProtectedBody))).ToArray();
        try{
            var created=bodies.Single(x=>x.RootElement.GetProperty("Tool").GetString()=="AcademyDesk.ClassSession.Create").RootElement;
            var moved=bodies.Single(x=>x.RootElement.GetProperty("Tool").GetString()=="AcademyDesk.ClassSession.Reschedule").RootElement;
            Check(created.GetProperty("Plan").GetProperty("Id").GetGuid()==Guid.Empty&&created.GetProperty("Receipt").GetProperty("Session").GetProperty("Id").GetGuid()==classId,"created class ID comes from actual domain receipt");
            Check(moved.GetProperty("Plan").GetProperty("Id").GetGuid()==classId&&moved.GetProperty("Source").GetProperty("Summary").GetProperty("StartUtc").GetDateTime()==witness.GetProperty("createdStartUtc").GetDateTime(),"move freezes exact original class source and record identity");
            Check(bodies.All(x=>x.RootElement.GetProperty("ApprovalId").GetGuid()!=Guid.Empty&&x.RootElement.GetProperty("Labels").GetProperty("Batch").GetString()==batchRow.Name),"separate approvals bind readable scoped class review");
        }finally{foreach(var body in bodies)body.Dispose();}
        Check(drafts.All(x=>!x.ProtectedBody.Contains("meet.example.invalid",StringComparison.Ordinal)),"raw class details remain encrypted at rest");
        Check(await TaskDemoFingerprint(factory)==ledger,"financial rows and exact totals unchanged");
        Check(await db.Students.AnyAsync(x=>x.AcademyId==academy&&x.StudentNumber=="QA-D129-MANUAL"&&x.FirstName=="Ravi"&&x.DateOfBirth==new DateOnly(1999,4,5)),"Manual intake commits while Core is unavailable");
        Check(await db.Students.CountAsync(x=>x.AcademyId==academy)==13&&await db.Enrollments.CountAsync(x=>x.AcademyId==academy)==12&&await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync()==6,"only expected Manual student added; enrollments and identities unchanged");
        PentaRequire(checks.Count==14,"Live class native coverage incomplete.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{run=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),passed=true,source=Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE"),checks,classId});
        var file=Path.Combine(manifest.Root,"task-demo-native.json");await PublishNativeWitnessAsync(file,bytes);var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var until=DateTime.UtcNow.AddSeconds(15);
        while(!File.Exists(file+".ack")&&DateTime.UtcNow<until)await Task.Delay(100);
        PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Class native witness requires exact retained-byte acknowledgement.");
        Console.WriteLine("PASS: CLASSLIVE NATIVE 14/14; actual model browser Identity SQL chain and Manual fallback; evidence acknowledged.");
    }
}
