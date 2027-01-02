using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private sealed class PlatformQuestionProbe
    {
        internal int Calls;
        internal string? Kind = "health";
        internal Func<Task>? During;
    }

    private sealed class PlatformQuestionFixturePlanner(PlatformQuestionProbe probe, AcademyDeskDbContext db,
        IdentityDbContext identity) : IPentaPlatformQuestionPlanner
    {
        public async Task<string?> InterpretAsync(Guid requestId, string text, string? previousKind, CancellationToken token)
        {
            PentaRequire(db.Database.CurrentTransaction is null && identity.Database.CurrentTransaction is null, "SQL spans platform model transport.");
            probe.Calls++;
            if (probe.During is not null) await probe.During();
            return probe.Kind;
        }
    }

    private sealed class PlatformQuestionAuditFault(string action) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
            InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context?.ChangeTracker.Entries<PlatformAuditEntry>().Any(x => x.State == EntityState.Added && x.Entity.Action == action) == true)
                throw new InvalidOperationException("Synthetic Platform mandatory audit fault.");
            return base.SavingChangesAsync(data, result, token);
        }
    }

    private static async Task VerifyPlatformQuestionsAsync(QaRunManifest manifest, QaApiFactory original, Guid academy,
        string platform, string admin, string teacher)
    {
        const string root = "/api/platform/penta/";
        var fixture = await SeedBrowserPlatformConversationAsync(original, academy);
        var probe = new PlatformQuestionProbe();
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:PlatformReadsEnabled"] = "true",
            ["Penta:PlatformConversationEnabled"] = "true" };
        QaApiFactory Configured(IInterceptor? interceptor = null) => new QaApiFactory(manifest, flags, isolatedDomainInterceptor: interceptor);
        using var configured = Configured();
        using var host = configured.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IPentaPlatformQuestionPlanner>(sp => new PlatformQuestionFixturePlanner(probe,
                sp.GetRequiredService<AcademyDeskDbContext>(), sp.GetRequiredService<IdentityDbContext>()))));
        using var client = host.CreateClient();
        async Task<HttpResponseMessage> Send(string? bearer, object body, HttpClient? target = null) {
            using var request = new HttpRequestMessage(HttpMethod.Post, root + "question") { Content = JsonContent.Create(body) };
            if (bearer is not null) request.Headers.Authorization = new("Bearer", bearer);
            return await (target ?? client).SendAsync(request);
        }
        object Input(string? previousKind = null) => new { requestId = Guid.NewGuid(), text = "Show the latest platform summary", previousKind };
        var checks = 0;
        void Pass(string name) { checks++; Console.WriteLine("PASS: PLATFORMQUESTION " + name); }
        async Task Status(string name, string? bearer, object body, HttpStatusCode status, bool noModel = false, HttpClient? target = null) {
            var calls = probe.Calls;
            using var response = await Send(bearer, body, target);
            RequireFinanceStatus(response, status, name);
            if (noModel) PentaRequire(calls == probe.Calls, "Denied request reached the model.");
            Pass(name);
        }
        async Task<Data> Domain<Data>(Func<AcademyDeskDbContext, Task<Data>> work) {
            using var scope = original.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());
        }
        await Status("anonymous denied", null, Input(), HttpStatusCode.Unauthorized, true);
        await Status("academy Admin denied", admin, Input(), HttpStatusCode.Forbidden, true);
        await Status("teacher denied", teacher, Input(), HttpStatusCode.Forbidden, true);
        var roleOnly = await LoginAsync(client, "qa-platform-flag-denied@example.invalid", "Synthetic!39Ab");
        await Status("PlatformOwner role label grants no authority", roleOnly, Input(), HttpStatusCode.Forbidden, true);
        await Status("claimed identity rejected", platform, new { requestId = Guid.NewGuid(), text = "Health", actorId = fixture.Owner }, HttpStatusCode.BadRequest, true);
        await Status("invalid follow-up topic rejected", platform, Input("billing"), HttpStatusCode.BadRequest, true);
        using (var disabled = new QaApiFactory(manifest, new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:PlatformReadsEnabled"] = "true" }))
        using (var off = disabled.CreateClient()) await Status("planner default off", platform, Input(), HttpStatusCode.NotFound, true, off);

        probe.Kind = "repeat";
        using (var repeat = await Send(platform, Input("support"))) {
            RequireFinanceStatus(repeat, HttpStatusCode.OK, "scoped new support read from repeat");
            using var json = JsonDocument.Parse(await repeat.Content.ReadAsStringAsync());
            var result = json.RootElement.GetProperty("result");
            var metrics = result.GetProperty("metrics");
            PentaRequire(result.GetProperty("kind").GetString() == "support" && metrics.GetProperty("open").GetInt32() == 2 &&
                metrics.GetProperty("highOrUrgent").GetInt32() == 1 && metrics.EnumerateObject().Count() == 2,
                "Support aggregate leaked fields or did not use current SQL totals.");
            Pass("repeat returns a fresh private-field-free aggregate");
        }
        await Status("repeat without context fails closed", platform, Input(), HttpStatusCode.ServiceUnavailable);
        probe.Kind = "unavailable";
        using (var blocked = await Send(platform, Input("support"))) {
            RequireFinanceStatus(blocked, HttpStatusCode.OK, "unsupported proposal");
            using var json = JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
            PentaRequire(json.RootElement.GetProperty("result").ValueKind == JsonValueKind.Null, "Unsupported request returned data."); Pass("unsupported request opens no records");
        }
        probe.Kind = "confirm";
        await Status("invented action fails closed", platform, Input(), HttpStatusCode.ServiceUnavailable);
        probe.Kind = null;
        await Status("unavailable provider withholds records", platform, Input(), HttpStatusCode.ServiceUnavailable);
        probe.Kind = "health";
        async Task Owner(bool value) {
            using var scope = original.Services.CreateScope();
            var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            (await identity.Users.SingleAsync(x => x.UserName == "penta-platform@example.invalid")).IsPlatformOwner = value;
            await identity.SaveChangesAsync();
        }
        probe.During = () => Owner(false);
        try { await Status("owner authority rechecked after inference", platform, Input(), HttpStatusCode.Forbidden); }
        finally { probe.During = null; await Owner(true); }

        foreach (var action in new[] { "PentaPlatformQuestionRequested", "PentaPlatformQuestionInterpreted" }) {
            var before = await Domain(db => db.PlatformAuditEntries.CountAsync(x => x.Action == "PentaPlatformHealthRead"));
            using var faultBase = Configured(new PlatformQuestionAuditFault(action));
            using var fault = faultBase.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddScoped<IPentaPlatformQuestionPlanner>(sp => new PlatformQuestionFixturePlanner(probe,
                    sp.GetRequiredService<AcademyDeskDbContext>(), sp.GetRequiredService<IdentityDbContext>()))));
            using var faultClient = fault.CreateClient();
            await Status("mandatory audit failure withholds result", platform, Input(), HttpStatusCode.ServiceUnavailable,
                action.EndsWith("Requested", StringComparison.Ordinal), faultClient);
            PentaRequire(before == await Domain(db => db.PlatformAuditEntries.CountAsync(x => x.Action == "PentaPlatformHealthRead")), "Failed audit leaked a completed read.");
        }
        PentaRequire(await Domain(db => db.PlatformSupportCases.AnyAsync(x => x.Id == fixture.OpenCase && x.Status == "Open")) &&
            await Domain(db => db.TenantOnboardingProfiles.AnyAsync(x => x.Id == fixture.Profile && x.Status == "InProgress")),
            "Read and fault cases changed Platform domain records.");
        Pass("support and onboarding domain state preserved");
        PentaRequire(checks == 16, "Platform question check count changed.");
        Console.WriteLine($"PASS: PLATFORMQUESTION REGRESSION {checks} passed with real Identity and disposable SQL.");
    }
}
