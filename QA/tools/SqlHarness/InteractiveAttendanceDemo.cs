using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
internal static partial class SqlHarnessEntryPoint
{
    private sealed class NativeInteractiveAttendance:IPentaAttendanceQuestionPlanner
    {
        internal IPentaAttendanceQuestionPlanner Inner=null!;internal string Source="";internal int Calls,Verified;
        public async Task<PentaAttendanceQuestionOutcome> InterpretAsync(Guid request,string text,string? expected,CancellationToken token){
            Calls++;var result=await Inner.InterpretAsync(request,text,expected,token);
            if(result.Plan is not null){PentaRequire(result.Runtime is not null&&result.Source==Source&&result.Prompt?.Length==64,"Attendance source acknowledgement failed.");Verified++;}return result;
        }
    }
    private static async Task VerifyInteractiveAttendanceAsync(QaApiFactory factory,QaRunManifest manifest,Guid academy,Guid session,Guid learner,string ledger,NativeInteractiveAttendance observer)
    {
        using var input=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(manifest.Root,"task-demo-browser.json")));
        var witness=input.RootElement;var checks=new List<string>();
        void Check(bool pass,string name){PentaRequire(pass,"Attendance live native: "+name);checks.Add(name);Console.WriteLine("PASS: ATTENDANCELIVE "+name);}
        Check(witness.GetProperty("passed").GetBoolean()&&witness.GetProperty("cases").GetArrayLength()==17,"seventeen actual browser outcomes");
        Check(observer.Calls==10&&observer.Verified==9,"nine verified actual model interpretations and one genuine outage");
        Check(await TaskDemoFingerprint(factory)==ledger,"invoice and payment exact values unchanged");
        using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var marks=await db.AttendanceRecords.AsNoTracking().ToArrayAsync();
        Check(marks.Length==1&&marks[0].AcademyId==academy&&marks[0].ClassSessionId==session&&marks[0].StudentId==learner&&marks[0].Status=="Absent"&&marks[0].Notes=="Train delay.","one exact scoped mark with optional note");
        var notices=await db.Notifications.AsNoTracking().ToArrayAsync();
        Check(notices.Length==1&&notices[0].AcademyId==academy&&notices[0].RecipientId==learner&&notices[0].Channel=="InApp"&&notices[0].Status=="Queued","one queued scoped in-app notice");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaTeacherAttendanceQuestionRequested")==10&&await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaTeacherAttendanceQuestionInterpreted")==9,"current-authority audits distinguish outage");
        Check(await db.AuditLogs.CountAsync(x=>x.AcademyId==academy&&x.Action=="PentaTeacherAttendanceMarked")==1,"exactly one mandatory attendance-save audit");
        Check(await db.PentaOnboardingDrafts.CountAsync()==1&&await db.PentaMiniTurns.CountAsync()==0,"one protected draft without fabricated model turns");
        var prepared=await db.PentaOnboardingDrafts.SingleAsync();Check(prepared.Status=="Succeeded"&&!prepared.ProtectedBody.Contains("Train delay.",StringComparison.Ordinal),"succeeded durable receipt remains encrypted");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{run=manifest.RunId.ToString("N"),parent=Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"),passed=true,source=observer.Source,checks});
        var file=Path.Combine(manifest.Root,"task-demo-native.json");await PublishNativeWitnessAsync(file,bytes);
        var digest=Convert.ToHexStringLower(SHA256.HashData(bytes));var until=DateTime.UtcNow.AddSeconds(15);
        while(!File.Exists(file+".ack")&&DateTime.UtcNow<until)await Task.Delay(100);
        PentaRequire(File.Exists(file+".ack")&&await File.ReadAllTextAsync(file+".ack")==digest,"Attendance native exact-byte acknowledgement missing.");
        Console.WriteLine("PASS: ATTENDANCELIVE NATIVE 9/9; actual model browser Identity SQL chain; evidence acknowledged.");
    }
}
