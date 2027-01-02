using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task VerifyInteractivePlatformAsync(QaApiFactory factory, QaRunManifest manifest, Guid academy, string ledger)
    {
        using var input = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(manifest.Root, "task-demo-browser.json")));
        var checks = new List<string>();
        void Check(bool condition, string name) {
            PentaRequire(condition, "Platform live native: " + name);
            checks.Add(name); Console.WriteLine("PASS: PLATFORMLIVE " + name);
        }
        Check(input.RootElement.GetProperty("passed").GetBoolean() && input.RootElement.GetProperty("cases").GetArrayLength() == 8,
            "eight actual browser outcomes");
        using var scope = factory.Services.CreateScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
        var owner = await identity.Users.SingleAsync(x => x.UserName == "platformowner@demo.example.invalid" && x.IsPlatformOwner);
        var audits = await db.PlatformAuditEntries.AsNoTracking().Where(x => x.Action.StartsWith("PentaPlatform")).ToArrayAsync();
        Check(audits.Length == 17 && audits.All(x => x.ActorUserId == owner.Id && x.EntityType == "Platform"), "all read audits belong to current Platform Owner");
        Check(audits.Count(x => x.Action == "PentaPlatformQuestionRequested") == 7 &&
            audits.Count(x => x.Action == "PentaPlatformQuestionInterpreted") == 6, "six successful interpretations plus one actual outage");
        Check(audits.Where(x => x.Action != "PentaPlatformQuestionRequested" && x.Action != "PentaPlatformQuestionInterpreted").Select(x => x.Action).Order()
            .SequenceEqual(new[] { "PentaPlatformHealthRead", "PentaPlatformOnboardingRead", "PentaPlatformSupportRead", "PentaPlatformSupportRead" }),
            "only requested summaries were read and the follow-up fetched a fresh support summary");
        Check((await db.PlatformSupportCases.Where(x => x.AcademyId == academy).Select(x => x.Status).ToArrayAsync()).Order()
            .SequenceEqual(new[] { "Open", "Open", "Resolved" }) &&
            await db.TenantOnboardingProfiles.AnyAsync(x => x.AcademyId == academy && x.Status == "InProgress"), "unsupported mutations left Platform records intact");
        Check(await TaskDemoFingerprint(factory) == ledger, "ledger remains unchanged");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { run = manifest.RunId.ToString("N"),
            parent = Environment.GetEnvironmentVariable("QA_PENTA_MODEL_PARENT_RUN"), passed = true,
            source = RequiredUnifiedSource("QA_EXPECT_PLATFORM_SOURCE"), checks });
        var file = Path.Combine(manifest.Root, "task-demo-native.json");
        await PublishNativeWitnessAsync(file, bytes);
        var digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!File.Exists(file + ".ack") && DateTime.UtcNow < deadline) await Task.Delay(100);
        PentaRequire(File.Exists(file + ".ack") && await File.ReadAllTextAsync(file + ".ack") == digest, "Platform native evidence acknowledgement missing.");
        Console.WriteLine($"PASS: PLATFORMLIVE NATIVE {checks.Count}/{checks.Count}; actual model, browser, Identity and SQL.");
    }
}
