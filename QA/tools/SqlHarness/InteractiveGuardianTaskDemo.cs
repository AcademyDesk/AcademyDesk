using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task VerifyGuardianTaskDemo(QaApiFactory factory, QaRunManifest manifest, Guid academy, Guid course, string ledger)
    {
        var inputFile = Path.Combine(manifest.Root, "task-demo-browser.json");
        if (!File.Exists(inputFile) || new FileInfo(inputFile).Length > 32768) throw new InvalidOperationException("The actual guardian browser witness is required.");
        using var input = JsonDocument.Parse(await File.ReadAllTextAsync(inputFile)); var expected = input.RootElement;
        PentaRequire(expected.GetProperty("passed").GetBoolean(), "Live guardian browser did not pass.");
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var checks = new List<string>();
        void Check(bool pass, string name) { PentaRequire(pass, "Guardian native check failed: " + name); checks.Add(name); Console.WriteLine("PASS: GUARDIANLIVE " + name); }
        var student = await db.Students.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.StudentNumber == "QA-D118-MINOR");
        Check(student.Id == expected.GetProperty("studentId").GetGuid() && student.FirstName == "Mira" && student.LastName == "Sen" && student.DateOfBirth == new DateOnly(2016, 6, 18), "actual minor matches prompt and receipt");
        Check(string.IsNullOrEmpty(student.Email) && string.IsNullOrEmpty(student.Phone), "optional student contact was not invented");
        var guardian = await db.Guardians.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.Id == expected.GetProperty("guardianId").GetGuid());
        Check(guardian.FirstName == "Anu" && guardian.LastName == "Sen" && guardian.Email == "anu.sen@demo.example.invalid" && string.IsNullOrEmpty(guardian.Phone), "guardian follow-up matches saved details without invented phone");
        var link = await db.StudentGuardians.AsNoTracking().SingleAsync(x => x.AcademyId == academy && x.StudentId == student.Id && x.GuardianId == guardian.Id);
        Check(link.Relationship == "Mother" && link.IsPrimary && link.CanAccessPortal && link.CanViewAcademicProgress && link.CanViewFinance && link.CanViewDocuments && link.CanManageLeave, "reviewed minor guardian relationship and required permissions saved");
        Check(await db.Students.CountAsync(x => x.AcademyId == academy) == 13 && await db.Guardians.CountAsync(x => x.AcademyId == academy) == 2 && await db.StudentGuardians.CountAsync(x => x.AcademyId == academy) == 2, "duplicate review did not add another student guardian or link");
        Check(await db.AuditLogs.CountAsync(x => x.AcademyId == academy && x.Action == "PentaTaskStudentCreated" && x.ActorUserId != null) == 1, "one attributed student creation audit");
        Check(await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.Status == "TaskStudentSucceeded") == 1, "one encrypted successful student operation retained");
        Check(await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.Status == "TaskBatchCancelled") == 1 && !await db.PentaOnboardingDrafts.AnyAsync(x => x.AcademyId == academy && x.Status == "TaskBatchSucceeded"), "authorized batch cancellation created no successful batch operation");
        foreach (var action in new[] { "PentaTaskBatchPrepared", "PentaTaskBatchApproved", "PentaTaskBatchCancelled" })
            Check(await db.AuditLogs.CountAsync(x => x.AcademyId == academy && x.Action == action && x.ActorUserId != null) == 1, action + " recorded exactly once");
        Check(!await db.AuditLogs.AnyAsync(x => x.AcademyId == academy && (x.Action == "PentaTaskBatchCreated" || x.Action == "PentaTaskEnrollmentCreated")), "no batch or enrollment completion claim audited");
        Check(await db.Batches.CountAsync(x => x.AcademyId == academy) == 4 && !await db.Batches.AnyAsync(x => x.AcademyId == academy && x.Name == "Mathematics Cedar") && await db.Batches.AnyAsync(x => x.AcademyId == academy && x.Name == "Mathematics — Weekend" && x.CourseId == course && x.Capacity == 12), "original duplicate batch unchanged and cancelled replacement absent");
        Check(await db.Enrollments.CountAsync(x => x.AcademyId == academy) == 12 && !await db.Enrollments.AnyAsync(x => x.AcademyId == academy && x.StudentId == student.Id), "dependent enrollment was never dispatched");
        Check(await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync() == 6, "no student guardian or privileged account provisioned");
        Check(await TaskDemoFingerprint(factory) == ledger, "invoice and reconciled payment rows and exact totals unchanged");
        PentaRequire(checks.Count == 16, "All sixteen native guardian checks are required.");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { run = manifest.RunId.ToString("N"), parent = Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), passed = true, source = Environment.GetEnvironmentVariable("QA_EXPECT_TASK_SOURCE"), checks, ledger, studentId = student.Id, guardianId = guardian.Id });
        var file = Path.Combine(manifest.Root, "task-demo-native.json"); await PublishNativeWitnessAsync(file, bytes);
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes)); var until = DateTime.UtcNow.AddSeconds(15);
        while (!File.Exists(file + ".ack") && DateTime.UtcNow < until) await Task.Delay(100);
        PentaRequire(File.Exists(file + ".ack") && await File.ReadAllTextAsync(file + ".ack") == digest, "Guardian native witness requires retained-byte acknowledgement.");
        Console.WriteLine("PASS: GUARDIANLIVE NATIVE 16/16; actual model browser minor partial failure cancellation duplicate; evidence acknowledged.");
    }
}
