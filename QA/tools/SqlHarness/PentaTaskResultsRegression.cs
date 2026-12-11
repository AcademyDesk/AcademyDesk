using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task VerifyPentaTaskResultsAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> work) {
            using var scope = original.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        var academy = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var course = await Db(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var student = await Db(db => db.Students.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var actor = await CreateAccessActorAsync(original, "qa-result-owner@example.invalid", "AcademyAdmin", academy);
        await CreateAccessActorAsync(original, "qa-result-other@example.invalid", "AcademyAdmin", academy);
        var bearer = await LoginAsync(baseClient, "qa-result-owner@example.invalid", "Synthetic!39Ab");
        var other = await LoginAsync(baseClient, "qa-result-other@example.invalid", "Synthetic!39Ab");
        var teacher = await LoginAsync(baseClient, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true",
            ["Penta:Tasks:BatchCreationEnabled"] = "true", ["Penta:Tasks:ResultCoordinationEnabled"] = "true" };
        var planner = new BatchTaskQaPlanner(course) { EnrollmentStudent = student };
        using var factory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner);
        using var client = factory.CreateClient();
        var root = $"/api/academies/{academy}/penta/chat/tasks/conversations";
        async Task<HttpResponseMessage> Send(string method, string path, object? body = null, string? token = null, bool anonymous = false, HttpClient? host = null) {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (!anonymous) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? bearer);
            if (body is not null) request.Content = JsonContent.Create(body);
            return await (host ?? client).SendAsync(request); }
        async Task<string> Snapshot() => await Db(async db => JsonSerializer.Serialize(new {
            batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            sessions = await db.PentaMiniSessions.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), turns = await db.PentaMiniTurns.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            audit = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        var checks = 0; void Pass(string text) { checks++; Console.WriteLine("PASS: TASKRESULT " + text); }
        async Task Refuse(string label, string method, string path, object? body, HttpStatusCode status, string? token = null, bool anonymous = false, HttpClient? host = null) {
            var before = await Snapshot(); var calls = planner.Calls;
            using var response = await Send(method, path, body, token, anonymous, host); RequireFinanceStatus(response, status, label);
            if (before != await Snapshot() || calls != planner.Calls) throw new InvalidOperationException("Denied result request changed state or called the planner."); Pass(label); }
        var beforeBatches = await Db(db => db.Batches.CountAsync()); var beforeEnrollments = await Db(db => db.Enrollments.CountAsync());
        using var start = await Send("POST", root); RequireFinanceStatus(start, HttpStatusCode.Created, "result conversation");
        var session = (await start.Content.ReadFromJsonAsync<MiniSessionView>())!;
        var conversation = root + $"/{session.ConversationId}"; long version = 0;
        async Task<PentaTaskTurnReceipt> Turn(string kind) {
            planner.Kind = kind;
            using var response = await Send("POST", conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), version, "Continue the synthetic task plan."));
            RequireFinanceStatus(response, HttpStatusCode.Created, "result turn");
            var value = (await response.Content.ReadFromJsonAsync<PentaTaskTurnReceipt>())!; version = value.Version; return value; }
        await Turn("create");
        var preparation = conversation + "/steps/enroll/preparation";
        await Refuse("uncommitted dependency is not materialized", "GET", preparation, null, HttpStatusCode.Conflict);
        var operation = conversation + $"/batches/{Guid.NewGuid()}";
        using var preparedResponse = await Send("POST", operation + "/prepare", new PentaBatchPreparation(version, "batch"));
        RequireFinanceStatus(preparedResponse, HttpStatusCode.Created, "result batch prepare");
        var prepared = (await preparedResponse.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
        await Refuse("active approval still freezes plan edits", "POST", conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), version, "Change the plan."), HttpStatusCode.Conflict);
        using var approvedResponse = await Send("POST", operation + "/approve", new PentaBatchDecision(prepared.Revision, prepared.PayloadHash, Intent: "ApproveBatchCreation"));
        RequireFinanceStatus(approvedResponse, HttpStatusCode.OK, "result batch approve");
        var approved = (await approvedResponse.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
        var decision = new PentaBatchDecision(approved.Revision, approved.PayloadHash, approved.ApprovalId);
        using var executed = await Send("POST", operation + "/execute", decision); RequireFinanceStatus(executed, HttpStatusCode.Created, "result batch execute");
        var saved = (await executed.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
        if (saved.Receipt is not { } receipt || await Db(db => db.Batches.CountAsync()) != beforeBatches + 1) throw new InvalidOperationException("Result flow did not create exactly one real batch.");
        Pass("one approved batch provides a real committed result");
        async Task ReadPreparation() {
            using var response = await Send("GET", preparation); RequireFinanceStatus(response, HttpStatusCode.OK, "dependency preparation");
            var value = (await response.Content.ReadFromJsonAsync<PentaTaskStepPreparation>())!;
            if (value.ExecutionEnabled || value.Status != "ready-for-host-validation" || value.SourceReceipts.Count != 1 || value.SourceReceipts[0] != receipt.ReceiptId.ToString("D") ||
                value.Fields.GetProperty("BatchId").GetProperty("value").GetString() != receipt.BatchId.ToString("D") ||
                value.Fields.GetProperty("StudentId").GetProperty("value").GetString() != student.ToString("D"))
                throw new InvalidOperationException("Dependency preview did not use the actual scoped committed identity."); }
        await ReadPreparation(); Pass("dependent enrollment payload uses verified batch ID and receipt, with execution disabled");
        await Refuse("anonymous cannot read produced IDs", "GET", preparation, null, HttpStatusCode.Unauthorized, anonymous: true);
        await Refuse("Teacher cannot read owner task results", "GET", preparation, null, HttpStatusCode.Forbidden, teacher);
        await Refuse("other actor cannot read owner task results", "GET", preparation, null, HttpStatusCode.NotFound, other);
        await Refuse("completed step cannot be prepared again", "GET", conversation + "/steps/batch/preparation", null, HttpStatusCode.Conflict);
        var status = await Turn("status");
        if (!status.Message.Contains("1 of 2", StringComparison.Ordinal) || status.Tasks[0].GetProperty("status").GetString() != "succeeded" ||
            status.Tasks[1].GetProperty("status").GetString() != "ready-for-host-validation") throw new InvalidOperationException("Conversation forgot the committed result.");
        Pass("conversation continues with truthful completed and pending states");
        using (var recovered = await Send("GET", operation)) {
            RequireFinanceStatus(recovered, HttpStatusCode.OK, "result receipt after turn");
            if ((await recovered.Content.ReadFromJsonAsync<PentaBatchOperationView>())!.Receipt != receipt) throw new InvalidOperationException("Receipt changed after conversation turn."); }
        Pass("original receipt survives a later conversation turn");
        planner.EditStep = "enroll";
        var edited = await Turn("edit"); if (edited.Kind != "DRAFT") throw new InvalidOperationException("Unfinished step correction was blocked.");
        await ReadPreparation(); Pass("unfinished step correction preserves the saved batch identity");
        planner.EditStep = "batch"; planner.Name = "Unapproved replacement";
        var forbiddenEdit = await Turn("edit"); if (forbiddenEdit.Kind != "ERROR" || forbiddenEdit.Tasks[0].GetProperty("status").GetString() != "succeeded")
            throw new InvalidOperationException("Completed step was overwritten.");
        Pass("model cannot overwrite a completed step");
        var cancelled = await Turn("cancel"); if (cancelled.Kind != "UNSUPPORTED" || cancelled.Tasks.GetArrayLength() != 2)
            throw new InvalidOperationException("Cancellation forgot committed history.");
        Pass("plan cancellation cannot erase already committed work");
        await Refuse("new operation cannot replay the completed step", "POST", conversation + $"/batches/{Guid.NewGuid()}/prepare", new PentaBatchPreparation(version, "batch"), HttpStatusCode.Conflict);
        using (var retry = await Send("POST", operation + "/execute", decision)) RequireFinanceStatus(retry, HttpStatusCode.OK, "old receipt retry after unrelated edit");
        if (await Db(db => db.Batches.CountAsync()) != beforeBatches + 1) throw new InvalidOperationException("Old execution receipt was replayed as another batch.");
        Pass("idempotent old execution receipt survives unrelated corrections");
        var encrypted = await Db(db => db.PentaOnboardingDrafts.Where(x => x.SessionId == session.ConversationId).Select(x => x.ProtectedBody).SingleAsync());
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == session.ConversationId)).ProtectedBody += "!"; return await db.SaveChangesAsync(); });
        await Refuse("corrupt result cannot materialize a dependent ID", "GET", preparation, null, HttpStatusCode.ServiceUnavailable);
        await Refuse("corrupt result stops before model interpretation", "POST", conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), version, "Continue."), HttpStatusCode.ServiceUnavailable);
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == session.ConversationId)).ProtectedBody = encrypted; return await db.SaveChangesAsync(); });
        var audit = await Db(db => db.AuditLogs.AsNoTracking().SingleAsync(x => x.Id == receipt.AuditId));
        await Db(async db => { db.AuditLogs.Remove(await db.AuditLogs.SingleAsync(x => x.Id == receipt.AuditId)); return await db.SaveChangesAsync(); });
        await Refuse("missing real audit invalidates a claimed completed result", "GET", preparation, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { db.AuditLogs.Add(audit); return await db.SaveChangesAsync(); });
        var fault = new EnrollmentSharedAuditFault("PentaTaskStepPreparationRead");
        using (var failingFactory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedDomainInterceptor: fault))
        using (var failing = failingFactory.CreateClient()) await Refuse("mandatory dependency-read audit fails closed", "GET", preparation, null, HttpStatusCode.ServiceUnavailable, host: failing);
        if (fault.Hits != 1) throw new InvalidOperationException("Dependency-read audit fault not reached.");
        await ReadPreparation(); Pass("restored source proof recovers the same dependency without a mutation");
        if (await Db(db => db.Enrollments.CountAsync()) != beforeEnrollments || await Db(db => db.Batches.CountAsync()) != beforeBatches + 1)
            throw new InvalidOperationException("Preparation preview mutated enrollment or repeated batch creation.");
        Pass("exactly one batch and no unapproved enrollment writes");
        Console.WriteLine($"PASS: TASKRESULT REGRESSION {checks}/{checks}; verified batch receipt to enrollment fields; no enrollment execution or model qualification.");
    }
}
