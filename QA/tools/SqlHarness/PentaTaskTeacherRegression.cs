using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private sealed class TeacherTaskPlanner(Guid course) : IPentaTaskPlanner
    {
        internal int Calls;
        internal bool Batch, Edit;
        internal Dictionary<string, object> Fields = new();
        internal string BatchName = "Synthetic teacher group";
        public Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            Calls++;
            object F(string kind, object value) => new { kind, value };
            var steps = new List<object> { new { id = "teacher", tool_key = PentaTeacherCreationFields.Tool, tool_revision = 1, fields = Fields, bindings = new { }, depends_on = Array.Empty<string>() } };
            if (Batch) steps.Add(new { id = "batch", tool_key = PentaTaskCatalog.BatchCreate, tool_revision = 1,
                fields = new { Name = F("text", BatchName), CourseId = F("reference", course.ToString("D")), Capacity = F("integer", 8) },
                bindings = new { TeacherId = new { step_id = "teacher", output = "TeacherId" } }, depends_on = Array.Empty<string>() });
            return Task.FromResult(new PentaTaskPlannerOutcome(JsonSerializer.SerializeToElement(new {
                contract = PentaTaskDialogue.Contract, request_ref = request.GetProperty("request_ref").GetString(), kind = Edit ? "edit" : "create",
                plan = Edit ? null : (object)new { contract = PentaTaskPlanning.Contract, base_revision = 0, steps },
                edits = Edit ? new object[] { new { step_id = "teacher", set = Fields, remove = Array.Empty<string>() } } : Array.Empty<object>()
            })));
        }
    }

    private static async Task VerifyPentaTaskTeacherAsync(QaApiFactory original, HttpClient baseClient, QaRunManifest manifest)
    {
        async Task<T> Db<T>(Func<AcademyDeskDbContext, Task<T>> f) { using var s = original.Services.CreateScope(); return await f(s.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        var academy = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var foreign = await Db(db => db.Academies.Where(x => x.Name == "Synthetic Academy B").Select(x => x.Id).SingleAsync());
        var course = await Db(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var actor = await CreateAccessActorAsync(original, "qa-task-teacher@example.invalid", "AcademyAdmin", academy);
        await CreateAccessActorAsync(original, "qa-task-teacher-other@example.invalid", "AcademyAdmin", academy);
        var bearer = await LoginAsync(baseClient, "qa-task-teacher@example.invalid", "Synthetic!39Ab");
        var other = await LoginAsync(baseClient, "qa-task-teacher-other@example.invalid", "Synthetic!39Ab");
        var teacherBearer = await LoginAsync(baseClient, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var foreignBearer = await LoginAsync(baseClient, "qa-admin-b@example.invalid", "Synthetic!39Ab");
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true",
            ["Penta:Tasks:BatchCreationEnabled"] = "true", ["Penta:Tasks:ResultCoordinationEnabled"] = "true",
            ["Penta:Tasks:TeacherCreationEnabled"] = "true", ["Penta:Tasks:OutcomeContextEnabled"] = "true" };
        var planner = new TeacherTaskPlanner(course); var clock = new BatchTaskQaClock();
        using var factory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock);
        using var client = factory.CreateClient();
        var root = $"/api/academies/{academy}/penta/chat/tasks/conversations"; var checks = 0;
        void Pass(string name) { checks++; Console.WriteLine("PASS: TASKTEACHER " + name); }
        async Task<HttpResponseMessage> Send(string method, string path, object? body = null, string? token = null, bool anonymous = false, HttpClient? host = null)
        { using var message = new HttpRequestMessage(new HttpMethod(method), path); if (!anonymous) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? bearer); if (body is not null) message.Content = JsonContent.Create(body); return await (host ?? client).SendAsync(message); }
        async Task<T> Value<T>(string method, string path, object? body, HttpStatusCode status)
        { using var r = await Send(method, path, body); RequireFinanceStatus(r, status, "task teacher " + method); return (await r.Content.ReadFromJsonAsync<T>())!; }
        async Task<string> Snapshot() => await Db(async db => JsonSerializer.Serialize(new {
            teachers = await db.Teachers.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), audits = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        async Task<string> Identity() { using var s = original.Services.CreateScope(); var db = s.ServiceProvider.GetRequiredService<IdentityDbContext>(); return JsonSerializer.Serialize(new {
            users = await db.Users.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.UserName, x.Email, x.AcademyId, x.IsActive, x.IsPlatformOwner, x.SecurityStamp, x.PasswordHash }).ToArrayAsync(), roles = await db.UserRoles.AsNoTracking().OrderBy(x => x.UserId).ThenBy(x => x.RoleId).ToArrayAsync() }); }
        var identityBefore = await Identity();
        var money = await Db(async db => JsonSerializer.Serialize(new { invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), students = await db.Students.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        async Task Refuse(string name, string method, string path, object? body, HttpStatusCode status, string? token = null, bool anonymous = false, HttpClient? host = null)
        { var before = await Snapshot(); var calls = planner.Calls; using var r = await Send(method, path, body, token, anonymous, host); RequireFinanceStatus(r, status, name); if (await Snapshot() != before || planner.Calls != calls) throw new InvalidOperationException("Rejected teacher action mutated state or called the planner."); Pass(name); }
        async Task Fault(string action, string path, object? body, string method = "POST")
        { var fault = new EnrollmentSharedAuditFault(action); using var f = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock, isolatedDomainInterceptor: fault); using var c = f.CreateClient(); await Refuse("mandatory " + action + " audit rollback", method, path, body, HttpStatusCode.ServiceUnavailable, host: c); if (fault.Hits != 1) throw new InvalidOperationException("Required teacher audit fault was not reached."); }
        object F(string kind, object value) => new { kind, value };
        async Task<(string Conversation, string Operation)> Draft(string name, bool missing = false, Guid? branch = null, string? email = null, bool batch = false)
        {
            planner.Edit = false; planner.Batch = batch; planner.BatchName = "Synthetic teacher group " + name;
            planner.Fields = new() { ["FirstName"] = F("text", "Synthetic"), ["Phone"] = F("text", " ") };
            if (!missing) planner.Fields["LastName"] = F("text", name);
            if (branch is { } id) planner.Fields["BranchId"] = F("reference", id.ToString("D"));
            if (email is not null) planner.Fields["Email"] = F("text", email);
            var session = await Value<MiniSessionView>("POST", root, null, HttpStatusCode.Created); var path = root + "/" + session.ConversationId;
            await Value<PentaTaskTurnReceipt>("POST", path + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 0, "Create the new teacher" + (batch ? " and create their teaching batch." : ".")), HttpStatusCode.Created);
            return (path, path + "/teachers/" + Guid.NewGuid());
        }
        static PentaTaskTeacherPreparation Prep(long version = 1) => new(version, "teacher");
        static PentaTaskTeacherDecision Decision(PentaTaskTeacherView v, bool approve = false) => new(v.Revision, v.PayloadHash, v.ApprovalId, approve ? PentaTeacherCreationWorkflow.CreationIntent : null);
        async Task<PentaTaskTeacherView> Prepare(string path, long version = 1) => await Value<PentaTaskTeacherView>("POST", path + "/prepare", Prep(version), HttpStatusCode.Created);
        async Task<PentaTaskTeacherView> Approve(string path, PentaTaskTeacherView v) => await Value<PentaTaskTeacherView>("POST", path + "/approve", Decision(v, true), HttpStatusCode.OK);

        var main = await Draft("Main", true);
        var disabled = new Dictionary<string, string?>(flags) { ["Penta:Tasks:TeacherCreationEnabled"] = "false" };
        using (var f = new QaApiFactory(manifest, disabled, isolatedTaskPlanner: planner)) using (var c = f.CreateClient())
            await Refuse("independent teacher gate remains default off", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.NotFound, host: c);
        await Refuse("anonymous denied", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.Unauthorized, anonymous: true);
        await Refuse("teacher role denied", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.Forbidden, teacherBearer);
        await Refuse("foreign tenant actor denied", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.Forbidden, foreignBearer);
        await Refuse("other actor denied", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.NotFound, other);
        await Refuse("foreign route denied", "POST", main.Operation.Replace(academy.ToString(), foreign.ToString()) + "/prepare", Prep(), HttpStatusCode.Forbidden);
        await Refuse("credentials and caller authority are not preparation inputs", "POST", main.Operation + "/prepare", new { expectedVersion = 1, stepId = "teacher", password = "forbidden-input", tenantId = foreign }, HttpStatusCode.BadRequest);
        await Refuse("missing last name requires a followup", "POST", main.Operation + "/prepare", Prep(), HttpStatusCode.BadRequest);
        planner.Edit = true; planner.Fields = new() { ["LastName"] = F("text", "Main") };
        await Value<PentaTaskTurnReceipt>("POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "The last name is Main."), HttpStatusCode.Created);
        Pass("followup completes only the missing teacher detail");
        await Fault("PentaTaskTeacherPrepared", main.Operation + "/prepare", Prep(2));
        var prepared = await Prepare(main.Operation, 2);
        if (prepared.Fields.TryGetProperty("Phone", out _) || prepared.Fields.TryGetProperty("DateOfBirth", out _) || prepared.Receipt is not null || prepared.BranchLabel is not null)
            throw new InvalidOperationException("Teacher review invented optional fields or a success claim.");
        Pass("optional blanks omitted and exact fields reviewed without domain or account creation");
        await Refuse("pending approval prevents edits", "POST", main.Conversation + "/turns", new PentaTaskTurnInput(Guid.NewGuid(), 2, "Change the name"), HttpStatusCode.Conflict);
        await Refuse("execution needs explicit approval", "POST", main.Operation + "/execute", Decision(prepared), HttpStatusCode.Conflict);
        await Refuse("plain model yes is not approval", "POST", main.Operation + "/approve", Decision(prepared, true) with { Intent = "yes" }, HttpStatusCode.Conflict);
        await Refuse("payload substitution denied", "POST", main.Operation + "/approve", Decision(prepared, true) with { PayloadHash = new string('0', 64) }, HttpStatusCode.Conflict);
        await Refuse("stale revision denied", "POST", main.Operation + "/approve", Decision(prepared, true) with { Revision = 99 }, HttpStatusCode.Conflict);
        await Fault("PentaTaskTeacherApproved", main.Operation + "/approve", Decision(prepared, true));
        var approved = await Approve(main.Operation, prepared);
        await Fault("PentaTaskTeacherCreated", main.Operation + "/execute", Decision(approved));
        using (var s = original.Services.CreateScope()) { var db = s.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = false; await db.SaveChangesAsync(); }
        await Refuse("actor revoked after approval cannot save", "POST", main.Operation + "/execute", Decision(approved), HttpStatusCode.Forbidden);
        using (var s = original.Services.CreateScope()) { var db = s.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == actor)).IsActive = true; await db.SaveChangesAsync(); }
        using (var s = original.Services.CreateScope()) { var users = s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); if (!(await users.RemoveFromRoleAsync((await users.FindByIdAsync(actor.ToString()))!, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Role fixture failed."); }
        await Refuse("role revoked after approval cannot save", "POST", main.Operation + "/execute", Decision(approved), HttpStatusCode.Forbidden);
        using (var s = original.Services.CreateScope()) { var users = s.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); if (!(await users.AddToRoleAsync((await users.FindByIdAsync(actor.ToString()))!, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Role fixture restore failed."); }
        using (var discarded = await Send("POST", main.Operation + "/execute", Decision(approved))) RequireFinanceStatus(discarded, HttpStatusCode.Created, "teacher discarded success");
        var saved = await Value<PentaTaskTeacherView>("GET", main.Operation, null, HttpStatusCode.OK);
        if (saved.Receipt is not { } receipt || !await Db(db => db.Teachers.AnyAsync(x => x.Id == receipt.TeacherId && x.AcademyId == academy && x.LastName == "Main"))) throw new InvalidOperationException("Teacher receipt lacks its real saved row.");
        Pass("discarded success is GET recovered with a real teacher and mandatory audit");
        var calls = planner.Calls; var recovered = await Value<PentaTaskTeacherView>("GET", main.Operation, null, HttpStatusCode.OK);
        if (recovered.Receipt != receipt || planner.Calls != calls) throw new InvalidOperationException("Teacher GET recovery redispatched."); Pass("receipt GET never repeats interpretation or creation");
        await Value<PentaTaskTeacherView>("POST", main.Operation + "/execute", Decision(approved), HttpStatusCode.OK);
        if (await Db(db => db.Teachers.CountAsync(x => x.AcademyId == academy && x.LastName == "Main")) != 1) throw new InvalidOperationException("Teacher retry duplicated its row."); Pass("idempotent execution returns original receipt");
        await Fault("PentaTaskTeacherRecovered", main.Operation, null, "GET");
        await Refuse("completed step cannot replay under a new request", "POST", main.Conversation + "/teachers/" + Guid.NewGuid() + "/prepare", Prep(2), HttpStatusCode.Conflict);
        var mainSession = Guid.Parse(main.Conversation.Split('/').Last());
        var encrypted = await Db(db => db.PentaOnboardingDrafts.Where(x => x.SessionId == mainSession).Select(x => x.ProtectedBody).SingleAsync());
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == mainSession)).ProtectedBody += "!"; return await db.SaveChangesAsync(); });
        await Refuse("tampered completion cannot feed history or recovery", "GET", main.Operation, null, HttpStatusCode.ServiceUnavailable);
        await Db(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == mainSession)).ProtectedBody = encrypted; return await db.SaveChangesAsync(); });
        var duplicate = await Draft("Main"); await Refuse("possible matching name held for Manual review", "POST", duplicate.Operation + "/prepare", Prep(), HttpStatusCode.Conflict);
        await Db(async db => { db.Teachers.Add(new Teacher { AcademyId = academy, FirstName = "Synthetic", LastName = "Inactive", Email = "held-teacher@example.invalid", IsActive = false }); return await db.SaveChangesAsync(); });
        var inactive = await Draft("Inactive"); await Refuse("inactive matching name is not silently duplicated", "POST", inactive.Operation + "/prepare", Prep(), HttpStatusCode.Conflict);
        var emailDuplicate = await Draft("Different", email: "held-teacher@example.invalid"); await Refuse("matching email held without automatic merge", "POST", emailDuplicate.Operation + "/prepare", Prep(), HttpStatusCode.Conflict);
        var foreignBranch = new Branch { AcademyId = foreign, Name = "Foreign synthetic branch" };
        var branch = new Branch { AcademyId = academy, Name = "Synthetic teacher campus" };
        await Db(async db => { db.AddRange(foreignBranch, branch); return await db.SaveChangesAsync(); });
        var badBranch = await Draft("ForeignBranch", branch: foreignBranch.Id);
        await Refuse("foreign branch rejected without label leakage", "POST", badBranch.Operation + "/prepare", Prep(), HttpStatusCode.BadRequest);
        var cancelled = await Draft("Cancel"); var cancelView = await Prepare(cancelled.Operation);
        await Value<PentaTaskTeacherView>("POST", cancelled.Operation + "/cancel", Decision(cancelView), HttpStatusCode.OK);
        await Refuse("cancelled teacher cannot execute", "POST", cancelled.Operation + "/execute", Decision(cancelView), HttpStatusCode.Conflict);
        var bound = await Draft("Bound", branch: branch.Id, batch: true); var boundView = await Prepare(bound.Operation);
        if (boundView.BranchLabel != branch.Name) throw new InvalidOperationException("Branch review did not resolve its own academy name.");
        await Db(async db => { (await db.Branches.SingleAsync(x => x.Id == branch.Id)).Name = "Renamed campus after review"; return await db.SaveChangesAsync(); });
        boundView = await Approve(bound.Operation, boundView);
        if (boundView.BranchLabel != branch.Name) throw new InvalidOperationException("Teacher approval silently renamed the reviewed branch.");
        boundView = await Value<PentaTaskTeacherView>("POST", bound.Operation + "/execute", Decision(boundView), HttpStatusCode.Created);
        var batchPath = bound.Conversation + "/batches/" + Guid.NewGuid();
        var batch = await Value<PentaBatchOperationView>("POST", batchPath + "/prepare", new PentaBatchPreparation(1, "batch"), HttpStatusCode.Created);
        if (batch.Details.TeacherId != boundView.Receipt!.TeacherId || batch.Labels?.Teacher != "Synthetic Bound") throw new InvalidOperationException("Batch did not bind the verified new teacher.");
        batch = await Value<PentaBatchOperationView>("POST", batchPath + "/approve", new PentaBatchDecision(batch.Revision, batch.PayloadHash, Intent: "ApproveBatchCreation"), HttpStatusCode.OK);
        await Value<PentaBatchOperationView>("POST", batchPath + "/execute", new PentaBatchDecision(batch.Revision, batch.PayloadHash, batch.ApprovalId), HttpStatusCode.Created);
        Pass("new teacher receipt supplies exact teacher ID and name to a separately approved saved batch");
        for (var n = 1; n <= 5; n++)
        {
            var left = await Draft("Race" + n); var right = await Draft("Race" + n);
            var l = await Approve(left.Operation, await Prepare(left.Operation)); var r = await Approve(right.Operation, await Prepare(right.Operation));
            var responses = await Task.WhenAll(Send("POST", left.Operation + "/execute", Decision(l)), Send("POST", right.Operation + "/execute", Decision(r)));
            using (responses[0]) using (responses[1]) if (!responses.Select(x => (int)x.StatusCode).Order().SequenceEqual(new[] { 201, 409 })) throw new InvalidOperationException("Teacher contention requires exactly201/409, no429.");
            if (await Db(db => db.Teachers.CountAsync(x => x.AcademyId == academy && x.LastName == "Race" + n)) != 1) throw new InvalidOperationException("Concurrent teacher duplicate persisted.");
            Pass("concurrent teacher " + n + " keeps one row with201/409, no429");
        }
        var expired = await Draft("Expiry"); var expiring = await Approve(expired.Operation, await Prepare(expired.Operation));
        clock.Value = clock.Value.AddMinutes(11);
        await Refuse("expired approval cannot save", "POST", expired.Operation + "/execute", Decision(expiring), HttpStatusCode.Gone);
        recovered = await Value<PentaTaskTeacherView>("GET", main.Operation, null, HttpStatusCode.OK);
        if (recovered.Receipt != receipt) throw new InvalidOperationException("Expired approval damaged completed teacher recovery.");
        Pass("completed teacher receipt remains recoverable after approval expiry");
        if (await Identity() != identityBefore) throw new InvalidOperationException("Teacher workflow created or changed login accounts/roles.");
        var afterMoney = await Db(async db => JsonSerializer.Serialize(new { invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), students = await db.Students.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        if (money != afterMoney) throw new InvalidOperationException("Teacher flow changed student/enrollment/finance rows.");
        Pass("Identity roles accounts and student enrollment financial rows unchanged");
        if (checks != 40) throw new InvalidOperationException("Teacher native acceptance coverage incomplete.");
        Console.WriteLine($"PASS: TASKTEACHER REGRESSION {checks}/{checks};5/5 concurrent duplicate races; teacher to batch committed; scripted planner only.");
    }
}
