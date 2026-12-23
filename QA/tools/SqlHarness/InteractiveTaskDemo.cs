using System.Security.Cryptography;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.DataProtection;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static string TaskDemoLoopback(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme != "http" || url.Host != "127.0.0.1" ||
            url.Port is < 1024 or > 65535 || url.AbsolutePath != "/" || url.UserInfo != "" || url.Query != "" || url.Fragment != "")
            throw new InvalidOperationException("A canonical loopback task URL is required.");
        return url.AbsoluteUri;
    }
    private static async Task<string> TaskDemoFingerprint(QaApiFactory factory)
    {
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.AcademyId, x.TotalAmount, x.Currency, x.Status }).ToArrayAsync();
        var payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.AcademyId, x.InvoiceId, x.Amount, x.Currency, x.Status }).ToArrayAsync();
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { invoices, payments })));
    }
    private static async Task VerifyTaskDemo(QaApiFactory factory, QaRunManifest manifest, Guid academy, Guid course, string ledger, bool unified = false)
    {
        var source = Path.Combine(manifest.Root, "task-demo-browser.json");
        if (!File.Exists(source) || new FileInfo(source).Length > 16384) throw new InvalidOperationException("The actual browser witness is required.");
        using var input = JsonDocument.Parse(await File.ReadAllTextAsync(source)); var expected = input.RootElement;
        PentaRequire(expected.GetProperty("passed").GetBoolean(), "Live browser did not pass.");
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var checks = new List<string>();
        void Check(bool pass, string name) { PentaRequire(pass, "Task live native check failed: " + name); checks.Add(name); Console.WriteLine("PASS: TASKLIVE " + name); }
        var student = await db.Students.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.StudentNumber == "QA-D117-AI");
        Check(student.Id == expected.GetProperty("studentId").GetGuid() && student.FirstName == "Nila" && student.LastName == "Desai" && student.DateOfBirth == new DateOnly(2001, 2, 3), "actual intake matches prompt follow-up and receipt");
        Check(await db.Students.CountAsync(x => x.AcademyId == academy && x.StudentNumber == "QA-D117-AI") == 1 && string.IsNullOrEmpty(student.Email), "one optional-field adult with no invented email");
        var batch = await db.Batches.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.Name == "Mathematics Dusk");
        Check(batch.Id == expected.GetProperty("batchId").GetGuid() && batch.CourseId == course && batch.Capacity == 8, "corrected batch uses actual scoped course and receipt");
        Check(!await db.Batches.AnyAsync(x => x.AcademyId == academy && x.Name == "Mathematics Dawn"), "unfinished correction did not create the old batch");
        var enrollment = await db.Enrollments.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.StudentId == student.Id && x.BatchId == batch.Id);
        Check(enrollment.Id == expected.GetProperty("enrollmentId").GetGuid() && enrollment.Status == "Active", "enrollment links actual student and batch exactly once");
        foreach (var action in new[] { "PentaTaskStudentCreated", "PentaTaskBatchCreated", "PentaTaskEnrollmentCreated" })
            Check(await db.AuditLogs.CountAsync(x => x.AcademyId == academy && x.Action == action && x.ActorUserId != null) == 1, action + " has one attributed completion audit");
        Check(await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && (x.Status == "TaskStudentSucceeded" || x.Status == "TaskBatchSucceeded" || x.Status == "TaskEnrollmentSucceeded")) == 3, "three encrypted succeeded operations remain recoverable");
        var manual = await db.Students.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.StudentNumber == "QA-D117-MANUAL");
        Check(manual.FirstName == "Ravi" && manual.LastName == "Iyer" && manual.DateOfBirth == new DateOnly(1999, 4, 5), "Manual intake commits while Core is unavailable");
        Check(await TaskDemoFingerprint(factory) == ledger, "invoice and reconciled payment rows and exact totals unchanged");
        Check(await db.Students.CountAsync(x => x.AcademyId == academy) == 14 && await db.Enrollments.CountAsync(x => x.AcademyId == academy) == 13, "only expected two students and one enrollment added");
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Check(await identity.Users.CountAsync() == 6, "no login accounts provisioned or credentials added");
        if (unified)
        {
            var conversation=expected.GetProperty("conversationId").GetGuid();
            var session=await db.PentaMiniSessions.SingleAsync(x=>x.Id==conversation&&x.AcademyId==academy);
            var protector=scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector(
                "PentaAcademyTasks.v1",academy.ToString("D"),session.ActorUserId.ToString("D"),conversation.ToString("D"));
            var rows=await db.PentaMiniTurns.AsNoTracking().Where(x=>x.SessionId==conversation&&x.AcademyId==academy&&x.ActorUserId==session.ActorUserId&&x.ProtectedReceipt!=null).OrderBy(x=>x.ExpectedVersion).ToArrayAsync();
            var receipts=rows.Select(x=>JsonSerializer.Deserialize<PentaTaskTurnReceipt>(protector.Unprotect(x.ProtectedReceipt!))!).ToArray();
            Check(receipts.Length==session.Version&&receipts.All(x=>x.ConversationId==conversation),"one actual protected unified transcript contains every browser turn");
            Check(receipts.Where(x=>x.Query is not null).All(x=>PentaQueryContract.ValidReceipt(x.Query,conversation,x.RequestId,x.Version))&&
                receipts.Any(x=>x.Query?.Result?.Entity=="teacher"&&x.Query.Result.Records.Any(r=>r.Label=="Nisha Iyer")),"real model teacher read and source-validated records retained");
            Check(receipts.Any(x=>x.Query?.Result?.Entity=="student-fees"&&x.Query.Result.Records.Any(r=>r.Label=="Riya Menon"&&r.Balances!.Any(b=>b.Currency=="INR"&&b.OutstandingExact=="2250.00"))),"real model read preserves exact reconciled INR2250.00");
            Check(receipts.Any(x=>x.Kind=="CLARIFICATION_REQUIRED")&&receipts.Any(x=>x.Kind=="CANCELLED")&&
                receipts.Any(x=>x.Query?.Result is not null&&x.Tasks.GetArrayLength()==3),"clarification cancellation and read interleaving retain legitimate draft");
        }
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { run = manifest.RunId.ToString("N"), parent = Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), passed = true, source = Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE"), checks, ledger, studentId = student.Id, batchId = batch.Id, enrollmentId = enrollment.Id });
        var file = Path.Combine(manifest.Root, "task-demo-native.json"); await PublishNativeWitnessAsync(file, bytes);
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes)); var until = DateTime.UtcNow.AddSeconds(15);
        while (!File.Exists(file + ".ack") && DateTime.UtcNow < until) await Task.Delay(100);
        PentaRequire(File.Exists(file + ".ack") && await File.ReadAllTextAsync(file + ".ack") == digest, "Native witness requires exact retained-byte acknowledgement.");
        Console.WriteLine($"PASS: TASKLIVE NATIVE {checks.Count}/{checks.Count}; actual model browser Identity SQL chain and Manual fallback; evidence acknowledged.");
    }
}
