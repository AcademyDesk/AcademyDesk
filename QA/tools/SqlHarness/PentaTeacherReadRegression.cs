using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private sealed class TeacherReadClock(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(now);
    }

    private static async Task VerifyTeacherWorkspaceReadsAsync(QaApiFactory original, HttpClient baseClient,
        QaRunManifest manifest, Guid academy, Guid foreign, AttendanceBrowserFixture f)
    {
        const string root = "/api/teacher/penta/workspace";
        var now = DateTime.UtcNow;
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:TeacherAttendanceEnabled"] = "true",
            ["Penta:TeacherWorkspaceReadsEnabled"] = "true" };
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> work) {
            using var scope = original.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());
        }
        async Task Identity(Func<IdentityDbContext, Task> work) {
            using var scope = original.Services.CreateScope(); await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>());
        }
        var batch = await Db(db => db.ClassSessions.Where(x => x.Id == f.Session).Select(x => x.BatchId).SingleAsync());
        var extra = await Db(async db => {
            var foreignBatch = new Batch { AcademyId = foreign, Name = "Foreign read batch", CourseId = Guid.NewGuid() };
            var cancelled = new ClassSession { AcademyId = academy, BatchId = batch, TeacherId = f.Teacher, StartUtc = now, EndUtc = now.AddHours(1), Status = "Cancelled" };
            var past = new ClassSession { AcademyId = academy, BatchId = batch, TeacherId = f.Teacher, StartUtc = now.AddSeconds(-1), EndUtc = now.AddHours(1) };
            var afterWindow = new ClassSession { AcademyId = academy, BatchId = batch, TeacherId = f.Teacher, StartUtc = now.AddDays(31), EndUtc = now.AddDays(31).AddHours(1) };
            var other = new ClassSession { AcademyId = academy, BatchId = batch, TeacherId = Guid.NewGuid(), StartUtc = now, EndUtc = now.AddHours(1) };
            var foreignSession = new ClassSession { AcademyId = foreign, BatchId = foreignBatch.Id, TeacherId = f.Teacher, StartUtc = now, EndUtc = now.AddHours(1) };
            var crossed = new ClassSession { AcademyId = academy, BatchId = foreignBatch.Id, TeacherId = f.Teacher, StartUtc = now, EndUtc = now.AddHours(1) };
            var sessions = Enumerable.Range(0, 12).Select(i => new ClassSession { AcademyId = academy, BatchId = batch, TeacherId = f.Teacher,
                StartUtc = now.AddHours(i), EndUtc = now.AddHours(i + 1), DeliveryMode = i == 0 ? "Online" : "Hybrid", RoomName = "Scoped room" }).ToArray();
            var duplicate = new Student { AcademyId = academy, FirstName = "Mira", LastName = "Attendance Test", StudentNumber = "READ-002",
                Email = "private-read@example.invalid", MedicalOrAccessibilityNotes = "Private synthetic field not in projection" };
            (await db.Students.SingleAsync(x => x.Id == f.Learner)).StudentNumber = "READ-001";
            var foreignLearner = new Student { AcademyId = foreign, FirstName = "Foreign", LastName = "Roster" };
            db.AddRange(foreignBatch, cancelled, past, afterWindow, other, foreignSession, crossed, duplicate, foreignLearner,
                new Enrollment { AcademyId = academy, BatchId = batch, StudentId = duplicate.Id, Status = "Active" },
                new Enrollment { AcademyId = academy, BatchId = batch, StudentId = foreignLearner.Id, Status = "Active" });
            db.AddRange(sessions);
            // Duplicate active enrollment must not duplicate a learner in the result.
            db.Enrollments.Add(new Enrollment { AcademyId = academy, BatchId = batch, StudentId = duplicate.Id, Status = "Active" });
            for (var i = 0; i < 12; i++) {
                var learner = new Student { AcademyId = academy, FirstName = "Roster", LastName = "Learner " + i };
                db.AddRange(learner, new Enrollment { AcademyId = academy, BatchId = batch, StudentId = learner.Id, Status = "Active" });
            }
            await db.SaveChangesAsync();
            return (sessions, crossed.Id, foreignSession: foreignSession.Id, other: other.Id);
        });
        using var host = new QaApiFactory(manifest, flags).WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(new TeacherReadClock(now))));
        using var client = host.CreateClient();
        var teacher = await LoginAsync(baseClient, AttendanceBrowserEmail, "Synthetic!39Ab");
        var admin = await LoginAsync(baseClient, "qa-admin-a@example.invalid", "Synthetic!39Ab");
        var student = await LoginAsync(baseClient, "qa-attendance-student@example.invalid", "Synthetic!39Ab");
        var checks = 0;
        void Pass(string name) { checks++; Console.WriteLine("PASS: TEACHERREAD " + name); }
        async Task<HttpResponseMessage> Send(string path, string? bearer, HttpClient? target = null) {
            using var request = new HttpRequestMessage(HttpMethod.Get, root + path);
            if (bearer is not null) request.Headers.Authorization = new("Bearer", bearer);
            return await (target ?? client).SendAsync(request);
        }
        async Task Status(string name, string path, string? bearer, HttpStatusCode code, HttpClient? target = null) {
            using var reply = await Send(path, bearer, target); RequireFinanceStatus(reply, code, name); Pass(name);
        }
        async Task<string> Domain() => await Db(async db => JsonSerializer.Serialize(new {
            marks = await db.AttendanceRecords.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            notices = await db.Notifications.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync()
        }));
        var domain = await Domain();
        await Status("anonymous denied", "/classes/upcoming", null, HttpStatusCode.Unauthorized);
        await Status("Admin cannot borrow Teacher reads", "/classes/upcoming", admin, HttpStatusCode.Forbidden);
        await Status("Student cannot borrow Teacher reads", "/classes/upcoming", student, HttpStatusCode.Forbidden);
        using (var reply = await Send("/classes/upcoming?teacherId=" + Guid.NewGuid() + "&academyId=" + foreign, teacher)) {
            RequireFinanceStatus(reply, HttpStatusCode.OK, "current assigned future classes");
            var page = (await reply.Content.ReadFromJsonAsync<PentaTeacherReadPage<PentaTeacherClassRead>>())!;
            PentaRequire(page.Protocol == PentaTeacherAttendanceWorkflow.ReadProtocol && page.AcademyId == academy && page.SessionId is null &&
                page.AsOfUtc == now && page.AsOfUtc.Kind == DateTimeKind.Utc && page.ThroughUtc == now.AddDays(31) && page.HasMore &&
                page.Rows.Select(x => x.Id).SequenceEqual(extra.sessions.Take(10).Select(x => x.Id)), "Class window/order/assignment/paging differs.");
            PentaRequire(page.Rows.All(x => x.StartUtc.Kind == DateTimeKind.Utc && x.EndUtc.Kind == DateTimeKind.Utc) &&
                page.Rows[0].RoomName is null && page.Rows[1].RoomName == "Scoped room", "Class location/time projection differs.");
            using var body = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
            PentaRequire(body.RootElement.GetProperty("rows")[0].EnumerateObject().Select(x => x.Name).Order().SequenceEqual(
                new[] { "batchId", "batchName", "deliveryMode", "endUtc", "id", "roomName", "startUtc" }), "Class read exposed extra fields.");
            Pass("31-day server window, chronological bounded current assignment, no claimed authority or fabricated links");
        }
        var rosterPath = $"/classes/{extra.sessions[0].Id:D}/roster";
        using (var reply = await Send(rosterPath, teacher)) {
            RequireFinanceStatus(reply, HttpStatusCode.OK, "bounded all-roster read");
            var page = (await reply.Content.ReadFromJsonAsync<PentaTeacherReadPage<PentaTeacherLearnerRead>>())!;
            PentaRequire(page.Protocol == PentaTeacherAttendanceWorkflow.ReadProtocol && page.AcademyId == academy && page.SessionId == extra.sessions[0].Id &&
                page.AsOfUtc == now && page.ThroughUtc is null && page.Rows.Length == 10 && page.HasMore && page.Rows.Select(x => x.Id).Distinct().Count() == 10,
                "Roster scope/bound/paging differs.");
            Pass("unfiltered roster is bounded and does not duplicate active enrollments");
        }
        using (var reply = await Send(rosterPath + "?q=Mira%20Attendance%20Test", teacher)) {
            RequireFinanceStatus(reply, HttpStatusCode.OK, "duplicate learner projection");
            var page = (await reply.Content.ReadFromJsonAsync<PentaTeacherReadPage<PentaTeacherLearnerRead>>())!;
            PentaRequire(page.Rows.Length == 2 && !page.HasMore && page.Rows.All(x => x.Name == "Mira Attendance Test") &&
                page.Rows.Select(x => x.StudentNumber).Order().SequenceEqual(new[] { "READ-001", "READ-002" }), "Duplicate-name record codes differ.");
            using var body = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
            PentaRequire(body.RootElement.GetProperty("rows").EnumerateArray().All(x => x.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                new[] { "id", "name", "studentNumber" })), "Roster exposed contact/medical/financial fields.");
            Pass("duplicate names have minimal record codes without extra private fields");
        }
        using (var reply = await Send(rosterPath + "?q=Paused", teacher)) {
            var page = (await reply.Content.ReadFromJsonAsync<PentaTeacherReadPage<PentaTeacherLearnerRead>>())!;
            RequireFinanceStatus(reply, HttpStatusCode.OK, "inactive enrollment excluded");
            PentaRequire(page.Rows.Length == 0 && !page.HasMore, "Inactive enrollment leaked."); Pass("inactive enrollment excluded");
        }
        foreach (var (name, id) in new[] { ("foreign class", extra.foreignSession), ("unassigned class", extra.other),
            ("cross-tenant batch reference", extra.Id), ("unknown class", Guid.NewGuid()) })
            await Status(name + " denied", $"/classes/{id:D}/roster", teacher, HttpStatusCode.Forbidden);
        foreach (var q in new[] { "", "x", new string('x', 81), "Mira\nTest" })
            await Status("invalid roster filter denied", rosterPath + "?q=" + Uri.EscapeDataString(q), teacher, HttpStatusCode.BadRequest);
        foreach (var path in new[] { "/classes/upcoming", rosterPath }) {
            using var off = new QaApiFactory(manifest, new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:TeacherAttendanceEnabled"] = "true" });
            using var offClient = off.CreateClient(); await Status("read flag default off", path, teacher, HttpStatusCode.NotFound, offClient);
        }
        foreach (var (path, action) in new[] { ("/classes/upcoming", "PentaTeacherUpcomingClassesRead"), (rosterPath, "PentaTeacherClassRosterRead") }) {
            var before = await Db(db => db.AuditLogs.CountAsync(x => x.Action == action));
            using var fault = new QaApiFactory(manifest, flags, isolatedDomainInterceptor: new EnrollmentSharedAuditFault(action));
            using var faultClient = fault.CreateClient(); await Status("mandatory read audit failure denies result", path, teacher, HttpStatusCode.ServiceUnavailable, faultClient);
            PentaRequire(before == await Db(db => db.AuditLogs.CountAsync(x => x.Action == action)), "Failed read audit committed.");
        }
        foreach (var change in new[] { "inactive", "stamp", "tenant", "profile", "role" }) {
            string? stamp = null; Guid? roleId = null;
            await Identity(async db => {
                var actor = await db.Users.SingleAsync(x => x.Id == f.Actor); stamp = actor.SecurityStamp;
                switch (change) {
                    case "inactive": actor.IsActive = false; break;
                    case "stamp": actor.SecurityStamp = Guid.NewGuid().ToString(); break;
                    case "tenant": actor.AcademyId = foreign; break;
                    case "profile": actor.TeacherId = null; break;
                    case "role": var membership = await db.UserRoles.SingleAsync(x => x.UserId == f.Actor); roleId = membership.RoleId; db.UserRoles.Remove(membership); break;
                }
                await db.SaveChangesAsync();
            });
            try {
                foreach (var path in new[] { "/classes/upcoming", rosterPath }) {
                    using var reply = await Send(path, teacher);
                    PentaRequire(reply.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, "Revoked Teacher read was not denied.");
                }
                Pass("fresh authority rejects " + change + " on both reads");
            } finally {
                await Identity(async db => {
                    var actor = await db.Users.SingleAsync(x => x.Id == f.Actor); actor.IsActive = true; actor.SecurityStamp = stamp;
                    actor.AcademyId = academy; actor.TeacherId = f.Teacher;
                    if (roleId is { } role) db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid> { UserId = f.Actor, RoleId = role });
                    await db.SaveChangesAsync();
                });
            }
        }
        PentaRequire(domain == await Domain(), "Teacher reads changed attendance/notices/drafts/ledger/enrollments."); Pass("all reads and faults preserve domain rows");
        PentaRequire(checks == 25, "Teacher read native case count changed.");
        Console.WriteLine($"PASS: TEACHERREAD REGRESSION {checks} passed; real Identity disposable SQL; no model interpretation or UI claim.");
    }
}
