using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private sealed record EnrollmentTaskCase(Guid Session, string Conversation, string Batch, string Enrollment);
    private static async Task VerifyPentaTaskEnrollmentAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> work) {
            using var scope = original.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task Auth(Func<IdentityDbContext, Task> work) { using var scope = original.Services.CreateScope(); await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>()); }
        var academy = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var foreign = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy B").Select(x => x.Id).SingleAsync());
        var course = await Db(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var student = await Db(db => db.Students.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var foreignStudent = await Db(db => db.Students.Where(x => x.AcademyId == foreign).Select(x => x.Id).SingleAsync());
        var actor = await CreateAccessActorAsync(original, "qa-task-admission@example.invalid", "AcademyAdmin", academy);
        await CreateAccessActorAsync(original, "qa-task-admission-other@example.invalid", "AcademyAdmin", academy);
        var bearer = await LoginAsync(baseClient, "qa-task-admission@example.invalid", "Synthetic!39Ab");
        var other = await LoginAsync(baseClient, "qa-task-admission-other@example.invalid", "Synthetic!39Ab");
        var teacher = await LoginAsync(baseClient, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var foreignActor = await LoginAsync(baseClient, "qa-admin-b@example.invalid", "Synthetic!39Ab");
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true",
            ["Penta:Tasks:BatchCreationEnabled"] = "true", ["Penta:Tasks:ResultCoordinationEnabled"] = "true", ["Penta:Tasks:EnrollmentCreationEnabled"] = "true" };
        var planner = new BatchTaskQaPlanner(course) { EnrollmentStudent = student };
        var clock = new BatchTaskQaClock();
        using var factory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock);
        using var client = factory.CreateClient();
        var root = $"/api/academies/{academy}/penta/chat/tasks/conversations";
        async Task<HttpResponseMessage> Send(string method, string path, object? body = null, string? token = null, bool anonymous = false, HttpClient? host = null) {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (!anonymous) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? bearer);
            if (body is not null) request.Content = JsonContent.Create(body);
            return await (host ?? client).SendAsync(request); }
        async Task<T> Value<T>(string method, string path, object? body, HttpStatusCode expected, HttpClient? host = null) {
            using var response = await Send(method, path, body, host: host); RequireFinanceStatus(response, expected, "task enrollment " + method);
            return (await response.Content.ReadFromJsonAsync<T>())!; }
        async Task<string> Snapshot() => await Db(async db => JsonSerializer.Serialize(new {
            batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), sessions = await db.PentaMiniSessions.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            turns = await db.PentaMiniTurns.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), audits = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        async Task<string> Money() => await Db(async db => JsonSerializer.Serialize(new {
            invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        var money = await Money(); var checks = 0; void Pass(string label) { checks++; Console.WriteLine("PASS: TASKENROLL " + label); }
        async Task Refuse(string label, string method, string path, object? body, HttpStatusCode status, string? token = null, bool anonymous = false, HttpClient? host = null) {
            var before = await Snapshot(); var calls = planner.Calls;
            using var response = await Send(method, path, body, token, anonymous, host); RequireFinanceStatus(response, status, label);
            if (before != await Snapshot() || calls != planner.Calls) throw new InvalidOperationException("Refused enrollment changed state or called the planner."); Pass(label); }
        async Task<EnrollmentTaskCase> Draft(string label) {
            planner.Kind = "create"; planner.Name = "Synthetic task admission " + label; planner.Code = "QA-ADMIT-" + label;
            var session = await Value<MiniSessionView>("POST", root, null, HttpStatusCode.Created);
            var conversation = root + $"/{session.ConversationId}";
            await Value<PentaTaskTurnReceipt>("POST", conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 0, "Create the synthetic group and enroll the learner."), HttpStatusCode.Created);
            return new(session.ConversationId, conversation, conversation + $"/batches/{Guid.NewGuid()}", conversation + $"/enrollments/{Guid.NewGuid()}"); }
        async Task SaveBatch(EnrollmentTaskCase item) {
            var prepared = await Value<PentaBatchOperationView>("POST", item.Batch + "/prepare", new PentaBatchPreparation(1, "batch"), HttpStatusCode.Created);
            var approved = await Value<PentaBatchOperationView>("POST", item.Batch + "/approve", new PentaBatchDecision(prepared.Revision, prepared.PayloadHash, Intent: "ApproveBatchCreation"), HttpStatusCode.OK);
            await Value<PentaBatchOperationView>("POST", item.Batch + "/execute", new PentaBatchDecision(approved.Revision, approved.PayloadHash, approved.ApprovalId), HttpStatusCode.Created); }
        static PentaTaskEnrollmentPreparation Preparation(long version = 1) => new(version, "enroll");
        static PentaTaskEnrollmentDecision Decision(PentaTaskEnrollmentView value, bool approval = false) =>
            new(value.Revision, value.PayloadHash, value.ApprovalId, approval ? PentaEnrollmentCreationWorkflow.ApprovalIntent : null);
        async Task<PentaTaskEnrollmentView> Prepare(EnrollmentTaskCase item) => await Value<PentaTaskEnrollmentView>("POST", item.Enrollment + "/prepare", Preparation(), HttpStatusCode.Created);
        async Task<PentaTaskEnrollmentView> Approve(EnrollmentTaskCase item, PentaTaskEnrollmentView value) => await Value<PentaTaskEnrollmentView>("POST", item.Enrollment + "/approve", Decision(value, true), HttpStatusCode.OK);
        async Task<PentaTaskEnrollmentView> Ready(EnrollmentTaskCase item) { await SaveBatch(item); return await Approve(item, await Prepare(item)); }
        async Task Fault(string audit, string label, string method, string path, object? body) {
            var interceptor = new EnrollmentSharedAuditFault(audit);
            using var badFactory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock, isolatedDomainInterceptor: interceptor);
            using var badClient = badFactory.CreateClient();
            await Refuse(label, method, path, body, HttpStatusCode.ServiceUnavailable, host: badClient);
            if (interceptor.Hits != 1) throw new InvalidOperationException("Required enrollment audit fault was not reached."); }

        var disabled = new Dictionary<string, string?>(flags) { ["Penta:Tasks:EnrollmentCreationEnabled"] = "false" };
        using (var off = new QaApiFactory(manifest, disabled, isolatedTaskPlanner: planner))
        using (var offClient = off.CreateClient()) await Refuse("independent enrollment gate refuses disabled route", "POST", root + $"/{Guid.NewGuid()}/enrollments/{Guid.NewGuid()}/prepare", Preparation(), HttpStatusCode.NotFound, host: offClient);
        var main = await Draft("Main");
        await Refuse("uncommitted batch dependency cannot prepare enrollment", "POST", main.Enrollment + "/prepare", Preparation(), HttpStatusCode.BadRequest);
        await SaveBatch(main);
        await Refuse("anonymous cannot prepare enrollment", "POST", main.Enrollment + "/prepare", Preparation(), HttpStatusCode.Unauthorized, anonymous: true);
        await Refuse("teacher cannot prepare admin enrollment", "POST", main.Enrollment + "/prepare", Preparation(), HttpStatusCode.Forbidden, teacher);
        await Refuse("other actor cannot access task conversation", "POST", main.Enrollment + "/prepare", Preparation(), HttpStatusCode.NotFound, other);
        await Refuse("other tenant cannot access enrollment operation", "POST", main.Enrollment + "/prepare", Preparation(), HttpStatusCode.Forbidden, foreignActor);
        await Refuse("browser cannot inject domain IDs", "POST", main.Enrollment + "/prepare", new { expectedVersion = 1, stepId = "enroll", studentId = foreignStudent }, HttpStatusCode.BadRequest);
        await Refuse("stale visible conversation version rejected", "POST", main.Enrollment + "/prepare", Preparation(2), HttpStatusCode.Conflict);
        await Fault("PentaTaskEnrollmentPrepared", "prepare audit failure rolls back draft", "POST", main.Enrollment + "/prepare", Preparation());
        var preparedMain = await Prepare(main);
        if (preparedMain.Admission.StudentId != student || preparedMain.PayloadHash.Length != 64 || string.IsNullOrWhiteSpace(preparedMain.Labels.Student) || preparedMain.Labels.Batch != "Synthetic task admission Main")
            throw new InvalidOperationException("Enrollment preview omitted verified IDs or human-readable scoped labels.");
        Pass("domain-assessed enrollment preview uses actual batch and resolved names");
        await Refuse("unapproved enrollment cannot execute", "POST", main.Enrollment + "/execute", Decision(preparedMain), HttpStatusCode.Conflict);
        await Refuse("forged review hash cannot approve", "POST", main.Enrollment + "/approve", Decision(preparedMain, true) with { PayloadHash = new string('a', 64) }, HttpStatusCode.Conflict);
        await Refuse("active enrollment approval freezes plan edits", "POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Change the learner."), HttpStatusCode.Conflict);
        await Fault("PentaTaskEnrollmentApproved", "approval audit failure rolls back authorization", "POST", main.Enrollment + "/approve", Decision(preparedMain, true));
        var approvedMain = await Approve(main, preparedMain);
        await Fault("PentaTaskEnrollmentCreated", "execution audit failure rolls back enrollment and receipt", "POST", main.Enrollment + "/execute", Decision(approvedMain));
        var beforeEnrollments = await Db(db => db.Enrollments.CountAsync());
        var saved = await Value<PentaTaskEnrollmentView>("POST", main.Enrollment + "/execute", Decision(approvedMain), HttpStatusCode.Created);
        if (saved.Receipt is not { } receipt || await Db(db => db.Enrollments.CountAsync()) != beforeEnrollments + 1 ||
            !await Db(db => db.AuditLogs.AnyAsync(x => x.Id == receipt.AuditId && x.ActorUserId == actor && x.Action == "PentaTaskEnrollmentCreated")))
            throw new InvalidOperationException("Enrollment did not commit one real attributed domain result.");
        Pass("approved enrollment commits one real row and completion audit");
        var callsBeforeRecovery = planner.Calls;
        var recovered = await Value<PentaTaskEnrollmentView>("GET", main.Enrollment, null, HttpStatusCode.OK);
        if (recovered.Receipt != receipt || planner.Calls != callsBeforeRecovery || await Db(db => db.Enrollments.CountAsync()) != beforeEnrollments + 1)
            throw new InvalidOperationException("GET-only discarded-response recovery repeated a mutation.");
        Pass("GET-only recovery returns original receipt without planner or dispatch");
        var retry = await Value<PentaTaskEnrollmentView>("POST", main.Enrollment + "/execute", Decision(approvedMain), HttpStatusCode.OK);
        if (retry.Receipt != receipt || await Db(db => db.Enrollments.CountAsync()) != beforeEnrollments + 1) throw new InvalidOperationException("Execute retry duplicated enrollment.");
        Pass("same approved execution retry is idempotent");
        planner.Kind = "status";
        var status = await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "What was saved?"), HttpStatusCode.Created);
        if (!status.Message.Contains("2 of 2", StringComparison.Ordinal) || status.Tasks.EnumerateArray().Any(x => x.GetProperty("status").GetString() != "succeeded"))
            throw new InvalidOperationException("Conversation lost committed enrollment outcome.");
        Pass("conversation reports both actual completed outcomes");
        if ((await Value<PentaTaskEnrollmentView>("GET", main.Enrollment, null, HttpStatusCode.OK)).Receipt != receipt) throw new InvalidOperationException("Later turn damaged enrollment recovery.");
        Pass("enrollment receipt survives a later conversation turn");
        planner.Kind = "edit"; planner.EditStep = "enroll";
        var completedEdit = await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 2, "Replace the saved enrollment."), HttpStatusCode.Created);
        if (completedEdit.Kind != "ERROR" || completedEdit.Tasks.EnumerateArray().Any(x => x.GetProperty("status").GetString() != "succeeded"))
            throw new InvalidOperationException("Model edit rewrote a completed enrollment.");
        Pass("model cannot rewrite completed enrollment history");
        await Refuse("new request cannot replay completed enrollment step", "POST", main.Conversation + $"/enrollments/{Guid.NewGuid()}/prepare", Preparation(3), HttpStatusCode.Conflict);
        await Refuse("completed enrollment cannot be cancelled as a draft", "POST", main.Enrollment + "/cancel", Decision(saved), HttpStatusCode.Conflict);
        await Fault("PentaTaskEnrollmentRecovered", "mandatory GET audit failure returns no success", "GET", main.Enrollment, null);
        var encrypted = await Db(db => db.PentaOnboardingDrafts.Where(x => x.SessionId == main.Session && x.Status == "TaskEnrollmentSucceeded").Select(x => x.ProtectedBody).SingleAsync());
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == main.Session && x.Status == "TaskEnrollmentSucceeded")).ProtectedBody += "!"; return await db.SaveChangesAsync(); });
        await Refuse("tampered encrypted enrollment result is refused", "GET", main.Enrollment, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == main.Session && x.Status == "TaskEnrollmentSucceeded")).ProtectedBody = encrypted; return await db.SaveChangesAsync(); });
        var audit = await Db(db => db.AuditLogs.AsNoTracking().SingleAsync(x => x.Id == receipt.AuditId));
        await Db(async db => { db.AuditLogs.Remove(await db.AuditLogs.SingleAsync(x => x.Id == receipt.AuditId)); return await db.SaveChangesAsync(); });
        await Refuse("missing attributed completion audit invalidates receipt", "GET", main.Enrollment, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { db.AuditLogs.Add(audit); return await db.SaveChangesAsync(); });
        var actual = await Db(db => db.Enrollments.AsNoTracking().SingleAsync(x => x.Id == receipt.Enrollment.Id));
        await Db(async db => { db.Enrollments.Remove(await db.Enrollments.SingleAsync(x => x.Id == receipt.Enrollment.Id)); return await db.SaveChangesAsync(); });
        await Refuse("missing real enrollment invalidates claimed success", "GET", main.Enrollment, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { db.Enrollments.Add(actual); return await db.SaveChangesAsync(); });
        var batchReceipt = (await Value<PentaBatchOperationView>("GET", main.Batch, null, HttpStatusCode.OK)).Receipt!;
        var batchAudit = await Db(db => db.AuditLogs.AsNoTracking().SingleAsync(x => x.Id == batchReceipt.AuditId));
        await Db(async db => { db.AuditLogs.Remove(await db.AuditLogs.SingleAsync(x => x.Id == batchReceipt.AuditId)); return await db.SaveChangesAsync(); });
        await Refuse("missing dependency batch proof invalidates enrollment receipt", "GET", main.Enrollment, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { db.AuditLogs.Add(batchAudit); return await db.SaveChangesAsync(); });

        planner.EnrollmentBatch = saved.Admission.BatchId;
        var duplicate = await Draft("Duplicate");
        await Refuse("existing Manual or AI admission cannot be duplicated", "POST", duplicate.Enrollment + "/prepare", Preparation(), HttpStatusCode.Conflict);
        planner.EnrollmentStudent = foreignStudent; var badStudent = await Draft("ForeignStudent");
        await Refuse("foreign student reference fails domain validation", "POST", badStudent.Enrollment + "/prepare", Preparation(), HttpStatusCode.BadRequest);
        planner.EnrollmentStudent = student; planner.EnrollmentBatch = null;
        var revoked = await Draft("Revoked"); var approvedRevoked = await Ready(revoked);
        await Db(async db => { (await db.Batches.SingleAsync(x => x.Id == approvedRevoked.Admission.BatchId)).Capacity = 0; return await db.SaveChangesAsync(); });
        await Refuse("capacity change after approval is revalidated at execution", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Conflict);
        await Db(async db => { (await db.Batches.SingleAsync(x => x.Id == approvedRevoked.Admission.BatchId)).Capacity = 8; return await db.SaveChangesAsync(); });
        await Auth(async db => { (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false; await db.SaveChangesAsync(); });
        await Refuse("actor deactivated after approval cannot execute", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Forbidden);
        await Auth(async db => { (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = true; await db.SaveChangesAsync(); });
        await Db(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).IsActive = false; return await db.SaveChangesAsync(); });
        await Refuse("tenant deactivated after approval cannot execute", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Forbidden);
        await Db(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).IsActive = true; return await db.SaveChangesAsync(); });
        Guid roleId = default;
        await Auth(async db => { var membership = await db.UserRoles.SingleAsync(x => x.UserId == actor); roleId = membership.RoleId; db.UserRoles.Remove(membership); await db.SaveChangesAsync(); });
        await Refuse("role revoked after approval cannot execute", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Forbidden);
        await Auth(async db => { db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid> { UserId = actor, RoleId = roleId }); await db.SaveChangesAsync(); });
        var modules = await Db(db => db.Academies.Where(x => x.Id == academy).Select(x => x.EnabledModulesJson).SingleAsync());
        await Db(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).EnabledModulesJson = "[]"; return await db.SaveChangesAsync(); });
        await Refuse("module revocation after approval cannot execute", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Forbidden);
        await Db(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).EnabledModulesJson = modules; return await db.SaveChangesAsync(); });
        clock.Value = clock.Value.AddMinutes(11);
        await Refuse("expired approval cannot execute", "POST", revoked.Enrollment + "/execute", Decision(approvedRevoked), HttpStatusCode.Gone);
        if ((await Value<PentaTaskEnrollmentView>("GET", main.Enrollment, null, HttpStatusCode.OK)).Receipt != receipt) throw new InvalidOperationException("Completed receipt expired with old approval.");
        Pass("completed enrollment remains recoverable after approval expiry"); clock.Value = clock.Value.AddMinutes(-11);
        var cancelled = await Draft("Cancelled"); await SaveBatch(cancelled); var cancelPrepared = await Prepare(cancelled);
        var cancelView = await Value<PentaTaskEnrollmentView>("POST", cancelled.Enrollment + "/cancel", Decision(cancelPrepared), HttpStatusCode.OK);
        await Refuse("cancelled enrollment cannot execute", "POST", cancelled.Enrollment + "/execute", Decision(cancelView), HttpStatusCode.Conflict);
        planner.Kind = "edit"; planner.EditStep = "enroll";
        var edited = await Value<PentaTaskTurnReceipt>("POST", cancelled.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Use Active enrollment."), HttpStatusCode.Created);
        if (edited.Kind != "DRAFT") throw new InvalidOperationException("Cancelled pending approval prevented correction.");
        Pass("cancelled pending enrollment permits correction while saved batch is retained");
        for (var attempt = 1; attempt <= 5; attempt++) {
            var email = $"qa-task-admission-race-{attempt}@example.invalid"; await CreateAccessActorAsync(original, email, "AcademyAdmin", academy);
            bearer = await LoginAsync(baseClient, email, "Synthetic!39Ab");
            var raced = await Draft("Race" + attempt); var approved = await Ready(raced);
            var before = await Db(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskEnrollmentCreated" || x.Action == "POST Enrollments"));
            var pair = await Task.WhenAll(Send("POST", raced.Enrollment + "/execute", Decision(approved)),
                Send("POST", $"/api/academies/{academy}/enrollments", new CreateEnrollmentRequest(approved.Admission.StudentId, approved.Admission.BatchId, approved.Admission.StartDate, approved.Admission.Status)));
            using (pair[0]) using (pair[1]) if (!pair.Select(x => (int)x.StatusCode).Order().SequenceEqual(new[] { 201, 409 }))
                throw new InvalidOperationException("Mixed task/Manual enrollment race requires201/409, no429.");
            if (await Db(db => db.Enrollments.CountAsync(x => x.AcademyId == academy && x.StudentId == approved.Admission.StudentId && x.BatchId == approved.Admission.BatchId)) != 1 ||
                await Db(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskEnrollmentCreated" || x.Action == "POST Enrollments")) != before + 1)
                throw new InvalidOperationException("Mixed enrollment race did not keep one enrollment and one creation audit.");
            Pass($"mixed task/Manual race {attempt}:201/409, one enrollment/audit, no429");
        }
        if (money != await Money()) throw new InvalidOperationException("Enrollment task altered financial ledger rows.");
        Pass("financial ledger unchanged");
        Console.WriteLine($"PASS: TASKENROLL REGRESSION {checks}/{checks};5/5 mixed task/Manual races; actual batch-to-enrollment commits; scripted planner only.");
    }
}
