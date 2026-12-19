using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task<string> LifecycleDemoPeopleFingerprint(QaApiFactory factory)
    {
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            students=await db.Students.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),guardians=await db.Guardians.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            links=await db.StudentGuardians.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),teachers=await db.Teachers.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),
            batches=await db.Batches.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync(),courses=await db.Courses.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync()})));
    }
    private static async Task VerifyEnrollmentLifecycleDemo(QaApiFactory factory,QaRunManifest manifest,Guid academy,string ledger,string people)
    {
        var inputFile=Path.Combine(manifest.Root,"task-demo-browser.json");
        PentaRequire(File.Exists(inputFile)&&new FileInfo(inputFile).Length<=32768,"Required actual lifecycle browser witness.");
        using var input=JsonDocument.Parse(await File.ReadAllTextAsync(inputFile));var expected=input.RootElement;
        PentaRequire(expected.GetProperty("passed").GetBoolean(),"Actual lifecycle browser did not pass.");
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();var checks=new List<string>();
        void Check(bool value,string label){PentaRequire(value,"Lifecycle native invariant failed: "+label);checks.Add(label);Console.WriteLine("PASS: LIFECYCLELIVE "+label);}
        var update=await db.Enrollments.AsNoTracking().SingleAsync(x=>x.AcademyId==academy&&x.Id==expected.GetProperty("updateId").GetGuid());
        Check(update.Status=="Paused"&&update.LifecycleReason=="Summer break"&&update.EndDate is null,"exact existing enrollment pause and reason");
        Check(await db.Students.AnyAsync(x=>x.Id==update.StudentId&&x.AcademyId==academy&&x.FirstName=="Meera"&&x.LastName=="Kapoor"),"scoped chosen learner Meera");
        var source=await db.Enrollments.AsNoTracking().SingleAsync(x=>x.AcademyId==academy&&x.Id==expected.GetProperty("transferSourceId").GetGuid());
        Check(source.Status=="Transferred"&&source.EndDate==new DateOnly(2026,12,20),"transfer preserves exact source history");
        var target=await db.Enrollments.AsNoTracking().SingleAsync(x=>x.AcademyId==academy&&x.Id==expected.GetProperty("transferId").GetGuid());
        Check(target.Id!=source.Id&&target.StudentId==source.StudentId&&target.BatchId==expected.GetProperty("targetBatchId").GetGuid()&&target.Status=="Active"&&target.StartDate==new DateOnly(2026,12,20)&&target.EndDate is null,"one exact replacement enrollment");
        Check(await db.Students.AnyAsync(x=>x.Id==source.StudentId&&x.AcademyId==academy&&x.FirstName=="Riya"&&x.LastName=="Menon")&&await db.Batches.AnyAsync(x=>x.Id==target.BatchId&&x.AcademyId==academy&&x.Name=="Mathematics — Weekend"),"scoped chosen Riya and destination batch");
        Check(await db.Enrollments.CountAsync(x=>x.AcademyId==academy)==13&&await db.Enrollments.CountAsync(x=>x.AcademyId==academy&&x.StudentId==source.StudentId&&x.BatchId==target.BatchId)==1,"only one additional enrollment row");
        Check(await db.PentaOnboardingDrafts.CountAsync(x=>x.AcademyId==academy&&x.Status=="TaskEnrollmentChangeSucceeded")==2,"two encrypted recoverable successful changes");
        foreach(var action in new[]{"PentaTaskEnrollmentLifecyclePrepared","PentaTaskEnrollmentLifecycleApproved","PentaTaskEnrollmentLifecycleChanged"})
            Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action==action&&x.ActorUserId!=null)==2,action+" exactly twice with current actor");
        Check(await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync()==6,"no login account changes");
        Check(await TaskDemoFingerprint(factory)==ledger&&await LifecycleDemoPeopleFingerprint(factory)==people,"finance and all non-enrollment records unchanged");
        PentaRequire(checks.Count==12,"All twelve lifecycle native invariants required.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{run=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),source=Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE"),passed=true,checks,ledger,people});
        var file=Path.Combine(manifest.Root,"task-demo-native.json");await PublishNativeWitnessAsync(file,bytes);
        var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var until=DateTime.UtcNow.AddSeconds(15);
        while(!File.Exists(file+".ack")&&DateTime.UtcNow<until)await Task.Delay(100);
        PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Exact lifecycle native witness acknowledgement required.");
        Console.WriteLine("PASS: LIFECYCLELIVE NATIVE 12/12; real model browser Identity SQL; evidence acknowledged.");
    }
}
