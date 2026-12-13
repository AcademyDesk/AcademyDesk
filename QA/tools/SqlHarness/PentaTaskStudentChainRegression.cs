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
    private sealed record StudentTaskCase(Guid Session, string Conversation, string Student, string Batch, string Enrollment, long Version = 1);
    private static async Task VerifyPentaTaskStudentChainAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> work) { using var scope = original.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        async Task<int> Users() { using var scope = original.Services.CreateScope(); return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.CountAsync(); }
        async Task Auth(Func<IdentityDbContext, Task> work) { using var scope = original.Services.CreateScope(); await work(scope.ServiceProvider.GetRequiredService<IdentityDbContext>()); }
        var academy = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var course = await Db(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var actor = await CreateAccessActorAsync(original, "qa-student-chain@example.invalid", "AcademyAdmin", academy);
        await CreateAccessActorAsync(original, "qa-student-chain-other@example.invalid", "AcademyAdmin", academy);
        var bearer = await LoginAsync(baseClient, "qa-student-chain@example.invalid", "Synthetic!39Ab");
        var teacher = await LoginAsync(baseClient, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var other = await LoginAsync(baseClient, "qa-student-chain-other@example.invalid", "Synthetic!39Ab");
        var foreign = await LoginAsync(baseClient, "qa-admin-b@example.invalid", "Synthetic!39Ab");
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true", ["Penta:Tasks:BatchCreationEnabled"] = "true",
            ["Penta:Tasks:ResultCoordinationEnabled"] = "true", ["Penta:Tasks:EnrollmentCreationEnabled"] = "true", ["Penta:Tasks:StudentCreationEnabled"] = "true", ["Penta:Tasks:OutcomeContextEnabled"] = "true" };
        var clock = new BatchTaskQaClock(); var planner = new BatchTaskQaPlanner(course) { EnrollmentStudent = Guid.NewGuid() };
        using var factory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock); using var client = factory.CreateClient();
        var root = $"/api/academies/{academy}/penta/chat/tasks";
        object Field(string type, object value) => new { kind = type, value };
        Dictionary<string, object> StudentFields(string label, string? birth = "2000-01-01") {
            var result = new Dictionary<string, object> { ["StudentFirstName"] = Field("text", "Synthetic"), ["StudentLastName"] = Field("text", label), ["StudentNumber"] = Field("text", "QA-CHAIN-" + label) };
            if (birth is not null) result["DateOfBirth"] = Field("date", birth); return result; }
        async Task<HttpResponseMessage> Send(string method, string path, object? body = null, string? token = null, bool anonymous = false, HttpClient? host = null) {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (!anonymous) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? bearer);
            if (body is not null) request.Content = JsonContent.Create(body); return await (host ?? client).SendAsync(request); }
        async Task<T> Value<T>(string method, string path, object? body, HttpStatusCode expected) { using var response = await Send(method, path, body);
            RequireFinanceStatus(response, expected, "student chain " + method);
            var raw = await response.Content.ReadAsByteArrayAsync(); using var json = JsonDocument.Parse(raw);
            if (typeof(T).GetProperty("ExpiresAtUtc") is not null &&
                (!json.RootElement.TryGetProperty("expiresAtUtc", out var expires) || expires.ValueKind != JsonValueKind.String ||
                 !expires.GetString()!.EndsWith('Z') || expires.GetDateTime().Kind != DateTimeKind.Utc))
                throw new InvalidOperationException("The actual SQL-backed task expiry must serialize as explicit UTC.");
            return JsonSerializer.Deserialize<T>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!; }
        async Task<string> Snapshot() => await Db(async db => JsonSerializer.Serialize(new {
            students = await db.Students.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), guardians = await db.Guardians.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            links = await db.StudentGuardians.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            audits = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), sessions = await db.PentaMiniSessions.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), turns = await db.PentaMiniTurns.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        async Task<string> Money() => await Db(async db => JsonSerializer.Serialize(new { invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        var money = await Money(); var checks = 0; void Pass(string label) { checks++; Console.WriteLine("PASS: STUDENTCHAIN " + label); }
        async Task Refuse(string label, string method, string path, object? body, HttpStatusCode status, string? token = null, bool anonymous = false, HttpClient? host = null) {
            var before = await Snapshot(); var users = await Users(); var calls = planner.Calls;
            using var response = await Send(method, path, body, token, anonymous, host); RequireFinanceStatus(response, status, label);
            if (before != await Snapshot() || users != await Users() || calls != planner.Calls) throw new InvalidOperationException("Refused student chain changed data or called the planner."); Pass(label); }
        async Task Fault(string action, string label, string method, string path, object? body) {
            var interceptor = new EnrollmentSharedAuditFault(action);
            using var f = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock, isolatedDomainInterceptor: interceptor); using var c = f.CreateClient();
            await Refuse(label, method, path, body, HttpStatusCode.ServiceUnavailable, host: c); if (interceptor.Hits != 1) throw new InvalidOperationException("Required student audit fault not reached."); }
        async Task<StudentTaskCase> Draft(string label, string? birth = "2000-01-01") {
            planner.Kind = "create"; planner.NewStudentFields = StudentFields(label, birth); planner.Name = "Synthetic chain " + label; planner.Code = "QA-CHAIN-B-" + label;
            var session = await Value<MiniSessionView>("POST", root + "/conversations", null, HttpStatusCode.Created); var path = root + $"/conversations/{session.ConversationId}";
            await Value<PentaTaskTurnReceipt>("POST", path + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 0, "Create a student, create a new group, and enroll that student in the group."), HttpStatusCode.Created);
            return new(session.ConversationId, path, path + $"/students/{Guid.NewGuid()}", path + $"/batches/{Guid.NewGuid()}", path + $"/enrollments/{Guid.NewGuid()}"); }
        static PentaTaskStudentDecision Decision(PentaTaskStudentView value, bool approve = false) => new(value.Revision, value.PayloadHash, value.ApprovalId, approve ? PentaOnboardingDraftService.CreationIntent : null);
        async Task<PentaTaskStudentView> Prepare(StudentTaskCase item) => await Value<PentaTaskStudentView>("POST", item.Student + "/prepare", new PentaTaskStudentPreparation(item.Version, "student"), HttpStatusCode.Created);
        async Task<PentaTaskStudentView> Approve(StudentTaskCase item, PentaTaskStudentView value) => await Value<PentaTaskStudentView>("POST", item.Student + "/approve", Decision(value, true), HttpStatusCode.OK);
        async Task<PentaTaskStudentView> Save(StudentTaskCase item) { var approved = await Approve(item, await Prepare(item)); return await Value<PentaTaskStudentView>("POST", item.Student + "/execute", Decision(approved), HttpStatusCode.Created); }

        var references = await Value<PentaTaskReferences>("GET", root + "/references?entity=course", null, HttpStatusCode.OK);
        if (!references.Options.Any(x => x.Id == course) || references.Options.Any(x => x.Id != course)) throw new InvalidOperationException("Reference choices leaked or omitted scoped course."); Pass("reference choices are scoped to current academy");
        await Refuse("teacher cannot read admin task references", "GET", root + "/references?entity=course", null, HttpStatusCode.Forbidden, teacher);
        var main = await Draft("Main", null);
        var initial = await Value<PentaTaskHistory>("GET", main.Conversation, null, HttpStatusCode.OK);
        if (initial.CurrentTasks.GetArrayLength() != 3 || !initial.CurrentTasks[0].GetProperty("issues").EnumerateArray().Any(x => x.GetProperty("field").GetString() == "DateOfBirth")) throw new InvalidOperationException("Missing birth date was not collected."); Pass("three related tasks retain missing student date of birth");
        await Refuse("incomplete student cannot be prepared", "POST", main.Student + "/prepare", new PentaTaskStudentPreparation(1, "student"), HttpStatusCode.BadRequest);
        planner.Kind = "edit"; planner.EditStep = "student"; planner.StudentEdits = new() { ["DateOfBirth"] = Field("date", "2000-01-01") };
        var completed = await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "The date of birth is 2000-01-01."), HttpStatusCode.Created); main = main with { Version = completed.Version };
        if (completed.Kind != "DRAFT" || completed.Tasks[0].GetProperty("issues").GetArrayLength() != 0) throw new InvalidOperationException("Followup did not complete only missing intake details."); Pass("conversational followup completes the existing intake step");
        var prep = new PentaTaskStudentPreparation(main.Version, "student");
        await Refuse("browser credential fields are rejected", "POST", main.Student + "/prepare", new { expectedVersion = main.Version, stepId = "student", studentTemporaryPassword = "not-a-credential-input" }, HttpStatusCode.BadRequest);
        await Refuse("anonymous cannot prepare intake", "POST", main.Student + "/prepare", prep, HttpStatusCode.Unauthorized, anonymous: true);
        await Refuse("teacher cannot prepare intake", "POST", main.Student + "/prepare", prep, HttpStatusCode.Forbidden, teacher);
        await Refuse("other actor cannot prepare intake", "POST", main.Student + "/prepare", prep, HttpStatusCode.NotFound, other);
        await Refuse("foreign tenant cannot prepare intake", "POST", main.Student + "/prepare", prep, HttpStatusCode.Forbidden, foreign);
        await Fault("PentaTaskStudentPrepared", "mandatory prepare audit rolls back draft", "POST", main.Student + "/prepare", prep);
        var prepared = await Prepare(main);
        if (prepared.Fields.TryGetProperty("StudentTemporaryPassword", out _) || !prepared.Fields.TryGetProperty("AdmissionDate", out _) || prepared.Receipt is not null) throw new InvalidOperationException("Review omitted defaults or included credentials."); Pass("exact reviewed intake has defaults and no credentials or success claim");
        await Refuse("student cannot execute before approval", "POST", main.Student + "/execute", Decision(prepared), HttpStatusCode.Conflict);
        await Refuse("ordinary model yes is not intake approval", "POST", main.Student + "/approve", Decision(prepared, true) with { Intent = "yes" }, HttpStatusCode.Conflict);
        await Fault("PentaTaskStudentApproved", "approval audit rolls back authorization", "POST", main.Student + "/approve", Decision(prepared, true));
        var approved = await Approve(main, prepared);
        await Fault("PentaTaskStudentCreated", "execution audit rolls back student guardian and receipt", "POST", main.Student + "/execute", Decision(approved));
        var usersBefore = await Users(); var saved = await Value<PentaTaskStudentView>("POST", main.Student + "/execute", Decision(approved), HttpStatusCode.Created);
        if (saved.Receipt is not { } receipt || receipt.GuardianId is not null || usersBefore != await Users() || !await Db(db => db.Students.AnyAsync(x => x.Id == receipt.StudentId && x.AcademyId == academy))) throw new InvalidOperationException("Intake did not save one adult without accounts."); Pass("approved optional-field adult intake creates real student without login accounts");
        var calls = planner.Calls; var recovered = await Value<PentaTaskStudentView>("GET", main.Student, null, HttpStatusCode.OK);
        if (recovered.Receipt != receipt || planner.Calls != calls) throw new InvalidOperationException("GET student recovery repeated interpretation."); Pass("GET-only receipt recovery performs no planner redispatch");
        await Refuse("completed student step cannot be replayed using another request", "POST", main.Conversation + $"/students/{Guid.NewGuid()}/prepare", prep, HttpStatusCode.Conflict);
        var batch = await Value<PentaBatchOperationView>("POST", main.Batch + "/prepare", new PentaBatchPreparation(main.Version, "batch"), HttpStatusCode.Created);
        batch = await Value<PentaBatchOperationView>("POST", main.Batch + "/approve", new PentaBatchDecision(batch.Revision, batch.PayloadHash, Intent: "ApproveBatchCreation"), HttpStatusCode.OK);
        batch = await Value<PentaBatchOperationView>("POST", main.Batch + "/execute", new PentaBatchDecision(batch.Revision, batch.PayloadHash, batch.ApprovalId), HttpStatusCode.Created);
        var enrollment = await Value<PentaTaskEnrollmentView>("POST", main.Enrollment + "/prepare", new PentaTaskEnrollmentPreparation(main.Version, "enroll"), HttpStatusCode.Created);
        if (enrollment.Admission.StudentId != receipt.StudentId || enrollment.Admission.BatchId != batch.Receipt!.BatchId) throw new InvalidOperationException("Enrollment did not bind both actual created identities."); Pass("enrollment review binds actual new student and new batch receipts");
        enrollment = await Value<PentaTaskEnrollmentView>("POST", main.Enrollment + "/approve", new PentaTaskEnrollmentDecision(enrollment.Revision, enrollment.PayloadHash, Intent: "ApproveEnrollmentCreate"), HttpStatusCode.OK);
        enrollment = await Value<PentaTaskEnrollmentView>("POST", main.Enrollment + "/execute", new PentaTaskEnrollmentDecision(enrollment.Revision, enrollment.PayloadHash, enrollment.ApprovalId), HttpStatusCode.Created);
        if (enrollment.Receipt is null || !await Db(db => db.Enrollments.AnyAsync(x => x.Id == enrollment.Receipt.Enrollment.Id && x.StudentId == receipt.StudentId && x.BatchId == batch.Receipt!.BatchId))) throw new InvalidOperationException("Full chain did not commit actual enrollment."); Pass("full new-student batch enrollment chain commits linked domain rows");
        var history = await Value<PentaTaskHistory>("GET", main.Conversation, null, HttpStatusCode.OK);
        if (history.CurrentTasks.EnumerateArray().Any(x => x.GetProperty("status").GetString() != "succeeded")) throw new InvalidOperationException("GET history lost actual completed outcomes."); Pass("reload history reports all three verified outcomes without model call");
        planner.Kind = "status";
        var status = await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), main.Version, "What is complete?"), HttpStatusCode.Created);
        var observations = planner.LastRequest.GetProperty("outcome_context").GetProperty("completed");
        if (observations.GetArrayLength() != 3 || observations.EnumerateArray().Any(x => x.TryGetProperty("identities", out _)) || !status.Message.Contains("3 of 3", StringComparison.Ordinal) ||
            System.Text.Encoding.UTF8.GetByteCount(planner.LastRequest.GetRawText()) > 16 * 1024) throw new InvalidOperationException("Planner did not receive bounded verified outcome context.");
        if (System.Environment.GetEnvironmentVariable("QA_TASK_CHAIN_REQUEST_FILE") is { Length: > 0 } contextFile) File.WriteAllText(contextFile, planner.LastRequest.GetRawText());
        Pass("planner receives verified completion context without authority or produced IDs");
        planner.Kind = "edit"; planner.StudentEdits = new() { ["StudentLastName"] = Field("text", "Overwrite") };
        var rejectedEdit = await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), status.Version, "Rename the saved intake."), HttpStatusCode.Created);
        if (rejectedEdit.Kind != "ERROR") throw new InvalidOperationException("Completed intake was rewritten."); Pass("completed intake cannot be rewritten by model output");
        var child = await Draft("Minor", "2016-01-01");
        await Refuse("minor intake requires guardian details", "POST", child.Student + "/prepare", new PentaTaskStudentPreparation(1, "student"), HttpStatusCode.BadRequest);
        planner.Kind = "edit"; planner.StudentEdits = new() { ["ParentFirstName"] = Field("text", "Synthetic"), ["ParentLastName"] = Field("text", "Guardian"), ["ParentEmail"] = Field("text", "guardian@example.invalid") };
        var childTurn = await Value<PentaTaskTurnReceipt>("POST", child.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "The guardian is Synthetic Guardian, guardian@example.invalid."), HttpStatusCode.Created); child = child with { Version = childTurn.Version };
        usersBefore = await Users(); var childSaved = await Save(child);
        if (childSaved.Receipt?.GuardianId is not { } guardian || usersBefore != await Users() || !await Db(db => db.StudentGuardians.AnyAsync(x => x.StudentId == childSaved.Receipt.StudentId && x.GuardianId == guardian && x.CanAccessPortal))) throw new InvalidOperationException("Minor guardian/domain flags or no-account boundary failed."); Pass("minor intake saves required guardian relationship without credentials or accounts");
        var duplicate = await Draft("Main"); planner.NewStudentFields = StudentFields("Main"); planner.NewStudentFields["StudentNumber"] = Field("text", "QA-OTHER-NUMBER");
        // Correct only its number in the already-owned plan, preserving the possible-match names/DOB.
        planner.Kind = "edit"; planner.StudentEdits = new() { ["StudentNumber"] = Field("text", "QA-OTHER-NUMBER") };
        var duplicateTurn = await Value<PentaTaskTurnReceipt>("POST", duplicate.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Use a different student number."), HttpStatusCode.Created);
        await Refuse("possible matching name and birth date requires review", "POST", duplicate.Student + "/prepare", new PentaTaskStudentPreparation(duplicateTurn.Version, "student"), HttpStatusCode.Conflict);
        var cancelled = await Draft("Cancelled"); var cancelPrepared = await Prepare(cancelled);
        var cancelResult = await Value<PentaTaskStudentView>("POST", cancelled.Student + "/cancel", Decision(cancelPrepared), HttpStatusCode.OK);
        var snapshot = await Snapshot();
        using (var cancelExecute = await Send("POST", cancelled.Student + "/execute", Decision(cancelResult))) RequireFinanceStatus(cancelExecute, HttpStatusCode.Conflict, "cancelled intake execute");
        if (snapshot != await Snapshot()) throw new InvalidOperationException("Cancelled intake mutated records.");
        planner.Kind = "edit"; planner.StudentEdits = new() { ["StudentLastName"] = Field("text", "Corrected pending") };
        var cancelEdit = await Value<PentaTaskTurnReceipt>("POST", cancelled.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Correct the pending name."), HttpStatusCode.Created);
        if (cancelEdit.Kind != "DRAFT") throw new InvalidOperationException("Cancelled intake did not release pending correction."); Pass("cancelled intake cannot execute and permits later correction");
        var revoked = await Draft("Revoked"); var approvedRevoked = await Approve(revoked, await Prepare(revoked));
        await Auth(async db => { (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false; await db.SaveChangesAsync(); });
        await Refuse("actor revoked after approval cannot create student", "POST", revoked.Student + "/execute", Decision(approvedRevoked), HttpStatusCode.Forbidden);
        await Auth(async db => { (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = true; await db.SaveChangesAsync(); });
        clock.Value = clock.Value.AddMinutes(11);
        await Refuse("expired student approval cannot execute", "POST", revoked.Student + "/execute", Decision(approvedRevoked), HttpStatusCode.Gone);
        if ((await Value<PentaTaskStudentView>("GET", main.Student, null, HttpStatusCode.OK)).Receipt != receipt) throw new InvalidOperationException("Completed student receipt expired with old approval."); Pass("completed student receipt survives approval expiry"); clock.Value = clock.Value.AddMinutes(-11);
        await Fault("PentaTaskStudentRecovered", "required GET audit fails closed", "GET", main.Student, null);
        var body = await Db(db => db.PentaOnboardingDrafts.Where(x => x.SessionId == main.Session && x.Status == "TaskStudentSucceeded").Select(x => x.ProtectedBody).SingleAsync());
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == main.Session && x.Status == "TaskStudentSucceeded")).ProtectedBody += "!"; return await db.SaveChangesAsync(); });
        await Refuse("tampered student receipt cannot feed dependent results", "GET", main.Student, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == main.Session && x.Status == "TaskStudentSucceeded")).ProtectedBody = body; return await db.SaveChangesAsync(); });
        var audit = await Db(db => db.AuditLogs.AsNoTracking().SingleAsync(x => x.Id == receipt.AuditId));
        await Db(async db => { db.AuditLogs.Remove(await db.AuditLogs.SingleAsync(x => x.Id == receipt.AuditId)); return await db.SaveChangesAsync(); });
        await Refuse("missing student completion audit blocks current history", "GET", main.Conversation, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { db.AuditLogs.Add(audit); return await db.SaveChangesAsync(); });
        for (var attempt = 1; attempt <= 5; attempt++) {
            var email = $"qa-student-chain-race-{attempt}@example.invalid"; await CreateAccessActorAsync(original, email, "AcademyAdmin", academy); bearer = await LoginAsync(baseClient, email, "Synthetic!39Ab");
            var raced = await Draft("Race" + attempt); var reviewed = await Prepare(raced); var authorized = await Approve(raced, reviewed);
            var payload = JsonSerializer.Serialize(new { tool_key = PentaOnboardingFields.Tool, tool_revision = 1, fields = reviewed.Fields });
            if (!PentaOnboardingFields.TryRead(payload, out var manual)) throw new InvalidOperationException("Manual race request could not be bound to reviewed fields.");
            var audits = await Db(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskStudentCreated" || x.Action == "POST StudentOnboarding"));
            var pair = await Task.WhenAll(Send("POST", raced.Student + "/execute", Decision(authorized)), Send("POST", $"/api/academies/{academy}/student-onboarding", manual));
            using (pair[0]) using (pair[1]) { var codes = pair.Select(x => (int)x.StatusCode).Order().ToArray(); if (!(codes.SequenceEqual(new[] { 201, 400 }) || codes.SequenceEqual(new[] { 200, 400 }))) throw new InvalidOperationException("Mixed student race requires one preserved Manual200 or task201 and one400, no429."); }
            if (await Db(db => db.Students.CountAsync(x => x.AcademyId == academy && x.StudentNumber == "QA-CHAIN-Race" + attempt)) != 1 ||
                await Db(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskStudentCreated" || x.Action == "POST StudentOnboarding")) != audits + 1) throw new InvalidOperationException("Student race duplicated record or creation audit.");
            Pass($"mixed intake/Manual race {attempt}:one success/400, one student/audit, no429");
        }
        if (money != await Money()) throw new InvalidOperationException("Student chain changed financial records."); Pass("invoice and payment ledger unchanged");
        Console.WriteLine($"PASS: STUDENTCHAIN REGRESSION {checks}/{checks};5/5 mixed intake/Manual races; new student batch enrollment committed; scripted planner only.");
    }
}
