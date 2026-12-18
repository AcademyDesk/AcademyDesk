using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Intelligence.Penta;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    // Synthetic plans qualify host orchestration only, not model understanding.
    private sealed class BatchTaskQaPlanner(Guid course) : IPentaTaskPlanner
    {
        internal int Calls;
        internal Guid Course = course;
        internal Guid? Teacher, Branch;
        internal Guid? EnrollmentStudent;
        internal Guid? EnrollmentBatch;
        internal Dictionary<string, object>? NewStudentFields, StudentEdits;
        internal JsonElement LastRequest;
        internal string EditStep = "batch";
        internal string Name = "Synthetic protected batch", Code = "QA-TASK-BATCH", Kind = "create";
        internal bool OmitCourse;
        public Task<PentaTaskPlannerOutcome> PlanAsync(JsonElement request, CancellationToken token)
        {
            Calls++; LastRequest = request.Clone();
            object Field(string kind, object value) => new { kind, value };
            var fields = new Dictionary<string, object> { ["Name"] = Field("text", Name), ["BatchCode"] = Field("text", Code), ["Capacity"] = Field("integer", 8) };
            if (!OmitCourse) fields["CourseId"] = Field("reference", Course.ToString("D"));
            if (Teacher.HasValue) fields["TeacherId"] = Field("reference", Teacher.Value.ToString("D"));
            if (Branch.HasValue) fields["BranchId"] = Field("reference", Branch.Value.ToString("D"));
            var steps = new List<object> { new { id = "batch", tool_key = PentaTaskCatalog.BatchCreate, tool_revision = 1, fields,
                bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() } };
            if (NewStudentFields is not null) steps.Insert(0, new { id = "student", tool_key = PentaOnboardingFields.Tool, tool_revision = 1,
                fields = NewStudentFields, bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() });
            if (EnrollmentStudent is { } student) {
                var enrollmentFields = new Dictionary<string, object>();
                var enrollmentBindings = new Dictionary<string, object>();
                if (NewStudentFields is null) enrollmentFields["StudentId"] = Field("reference", student.ToString("D"));
                else enrollmentBindings["StudentId"] = new { step_id = "student", output = "StudentId" };
                if (EnrollmentBatch is { } batch) enrollmentFields["BatchId"] = Field("reference", batch.ToString("D"));
                else enrollmentBindings["BatchId"] = new { step_id = "batch", output = "BatchId" };
                steps.Add(new { id = "enroll", tool_key = PentaEnrollmentFields.CreateTool, tool_revision = 1,
                    fields = enrollmentFields, bindings = enrollmentBindings, depends_on = Array.Empty<string>() });
            }
            object? plan = Kind == "create" ? new { contract = PentaTaskPlanning.Contract, base_revision = 0, steps } : null;
            object set = EditStep == "student" ? StudentEdits ?? new Dictionary<string, object>() : EditStep == "batch" ? new { Name = Field("text", Name) } : new { Status = Field("text", "Active") };
            object[] edits = Kind == "edit" ? [new { step_id = EditStep, set, remove = Array.Empty<string>() }] : [];
            return Task.FromResult(new PentaTaskPlannerOutcome(JsonSerializer.SerializeToElement(new {
                contract = PentaTaskDialogue.Contract, request_ref = request.GetProperty("request_ref").GetString(), kind = Kind, plan, edits })));
        }
    }
    private sealed record BatchTaskCase(Guid Session, Guid Request, string Route);
    private sealed class BatchTaskQaClock : TimeProvider
    {
        internal DateTimeOffset Value = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    private static async Task VerifyPentaTaskBatchAsync(QaApiFactory baseFactory, HttpClient baseClient, QaRunManifest manifest)
    {
        if (typeof(PentaTaskConversations).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is not null)
            throw new InvalidOperationException("Protected batch acceptance requires the source-only API.");
        async Task<T> WithDb<T>(Func<AcademyDeskDbContext, Task<T>> work)
        { using var scope = baseFactory.Services.CreateScope(); return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>()); }
        var academy = await WithDb(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var foreign = await WithDb(db => db.Academies.Where(x => x.Name == "Synthetic Academy B").Select(x => x.Id).SingleAsync());
        var course = await WithDb(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var ownerId = await CreateAccessActorAsync(baseFactory, "qa-task-batch@example.invalid", "AcademyAdmin", academy);
        await CreateAccessActorAsync(baseFactory, "qa-task-batch-other@example.invalid", "AcademyAdmin", academy);
        var owner = await LoginAsync(baseClient, "qa-task-batch@example.invalid", "Synthetic!39Ab");
        var other = await LoginAsync(baseClient, "qa-task-batch-other@example.invalid", "Synthetic!39Ab");
        var teacher = await LoginAsync(baseClient, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var foreignActor = await LoginAsync(baseClient, "qa-admin-b@example.invalid", "Synthetic!39Ab");
        var flags = new Dictionary<string, string?> { ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true", ["Penta:Tasks:BatchCreationEnabled"] = "true" };
        var planner = new BatchTaskQaPlanner(course);
        var clock = new BatchTaskQaClock();
        using var factory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedClock: clock);
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = null;
        var root = $"/api/academies/{academy}/penta/chat/tasks/conversations";
        var count = 0; void Pass(string label) { count++; Console.WriteLine("PASS: TASKBATCH " + label); }
        async Task<HttpResponseMessage> Send(string method, string route, object? body = null, string? bearer = null, HttpClient? host = null, bool anonymous = false)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), route);
            if (!anonymous) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer ?? owner);
            if (body is not null) request.Content = JsonContent.Create(body);
            return await (host ?? client).SendAsync(request);
        }
        async Task<string> Snapshot() => await WithDb(async db => JsonSerializer.Serialize(new {
            batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), drafts = await db.PentaOnboardingDrafts.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            audits = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        async Task<string> Ledger() => await WithDb(async db => JsonSerializer.Serialize(new {
            students = await db.Students.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(), payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync() }));
        var ledger = await Ledger();
        async Task Reject(string name, string method, string route, object? body, HttpStatusCode status, string? bearer = null, HttpClient? host = null, bool anonymous = false)
        {
            var before = await Snapshot(); var calls = planner.Calls;
            using var response = await Send(method, route, body, bearer, host, anonymous);
            RequireFinanceStatus(response, status, name);
            if (before != await Snapshot() || planner.Calls != calls) throw new InvalidOperationException("Rejected batch operation changed rows/audits or called the planner.");
            Pass(name);
        }
        async Task<BatchTaskCase> Draft(string label)
        {
            planner.Name = "Synthetic protected " + label; planner.Code = "QA-TASK-" + label; planner.Kind = "create";
            using var created = await Send("POST", root); RequireFinanceStatus(created, HttpStatusCode.Created, "task create");
            var session = (await created.Content.ReadFromJsonAsync<MiniSessionView>())!;
            using var turn = await Send("POST", root + $"/{session.ConversationId}/turns", new PentaTaskTurnInput(Guid.NewGuid(), 0, "Create the synthetic teaching batch."));
            RequireFinanceStatus(turn, HttpStatusCode.Created, "task plan");
            var request = Guid.NewGuid(); return new(session.ConversationId, request, root + $"/{session.ConversationId}/batches/{request}");
        }
        static PentaBatchPreparation Preparation() => new(1, "batch");
        static PentaBatchDecision Decision(PentaBatchOperationView view, bool approving = false) =>
            new(view.Revision, view.PayloadHash, view.ApprovalId, approving ? "ApproveBatchCreation" : null);
        async Task<PentaBatchOperationView> Prepare(BatchTaskCase item)
        { using var response = await Send("POST", item.Route + "/prepare", Preparation()); RequireFinanceStatus(response, HttpStatusCode.Created, "batch prepare"); return (await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!; }
        async Task<PentaBatchOperationView> Approve(BatchTaskCase item, PentaBatchOperationView view)
        { using var response = await Send("POST", item.Route + "/approve", Decision(view, true)); RequireFinanceStatus(response, HttpStatusCode.OK, "batch approve"); return (await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!; }

        var disabledFlags = new Dictionary<string, string?>(flags) { ["Penta:Tasks:BatchCreationEnabled"] = "false" };
        using (var disabledFactory = new QaApiFactory(manifest, disabledFlags, isolatedTaskPlanner: planner))
        using (var defaultHost = disabledFactory.CreateClient())
            await Reject("independent batch switch off returns404 while task chat is enabled", "POST", root + $"/{Guid.NewGuid()}/batches/{Guid.NewGuid()}/prepare", Preparation(), HttpStatusCode.NotFound, host: defaultHost);
        var item = await Draft("Main");
        await Reject("anonymous cannot prepare", "POST", item.Route + "/prepare", Preparation(), HttpStatusCode.Unauthorized, anonymous: true);
        await Reject("Teacher cannot prepare", "POST", item.Route + "/prepare", Preparation(), HttpStatusCode.Forbidden, teacher);
        await Reject("foreign actor cannot prepare", "POST", item.Route + "/prepare", Preparation(), HttpStatusCode.Forbidden, foreignActor);
        await Reject("same-academy other actor cannot prepare", "POST", item.Route + "/prepare", Preparation(), HttpStatusCode.NotFound, other);
        await Reject("foreign tenant route denied", "POST", item.Route.Replace(academy.ToString(), foreign.ToString()) + "/prepare", Preparation(), HttpStatusCode.Forbidden);
        await Reject("stale context refused", "POST", item.Route + "/prepare", new PentaBatchPreparation(2, "batch", 1), HttpStatusCode.Conflict);
        await Reject("stale plan refused", "POST", item.Route + "/prepare", new PentaBatchPreparation(1, "batch", 2), HttpStatusCode.Conflict);
        await Reject("other step refused", "POST", item.Route + "/prepare", new PentaBatchPreparation(1, "student", 1), HttpStatusCode.Conflict);
        await Reject("browser-supplied details and authority rejected", "POST", item.Route + "/prepare", new { expectedVersion = 1, planRevision = 1, stepId = "batch", tenantId = foreign, name = "Injected" }, HttpStatusCode.BadRequest);
        var beforeBatches = await WithDb(db => db.Batches.CountAsync());
        var prepared = await Prepare(item);
        var courseName = await WithDb(db => db.Courses.Where(x => x.Id == course && x.AcademyId == academy).Select(x => x.Name).SingleAsync());
        if (prepared.Labels != new PentaBatchReferenceLabels(courseName, null, null)) throw new InvalidOperationException("Batch review did not resolve its own academy course name or invented optional labels.");
        Pass("host resolves course label and omits unselected optional reference labels");
        if (prepared.Status != "Prepared" || prepared.Revision != 1 || prepared.ApprovalId is not null || prepared.Receipt is not null ||
            prepared.Details.TeacherId is not null || prepared.Details.BranchId is not null || prepared.Details.DeliveryMode != "InPerson" ||
            await WithDb(db => db.Batches.CountAsync()) != beforeBatches) throw new InvalidOperationException("Prepare wrote a batch or invented optional details.");
        Pass("exact protected task details prepared with optional defaults and no domain write");
        var callsBefore = planner.Calls;
        await Reject("bound plan cannot be silently edited", "POST", root + $"/{item.Session}/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Change the batch name."), HttpStatusCode.Conflict);
        if (planner.Calls != callsBefore) throw new InvalidOperationException("Bound plan edit called model.");
        await Reject("unapproved execution denied", "POST", item.Route + "/execute", Decision(prepared), HttpStatusCode.Conflict);
        await Reject("ordinary confirmation is not approval", "POST", item.Route + "/approve", Decision(prepared) with { Intent = "Confirm" }, HttpStatusCode.Conflict);
        await Reject("payload hash substitution refused", "POST", item.Route + "/approve", Decision(prepared, true) with { PayloadHash = new string('0', 64) }, HttpStatusCode.Conflict);
        await Reject("stale operation revision refused", "POST", item.Route + "/approve", Decision(prepared, true) with { Revision = 99 }, HttpStatusCode.Conflict);
        using (var response = await Send("GET", item.Route))
        { RequireFinanceStatus(response, HttpStatusCode.OK, "prepared GET"); var read = (await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!; if (read.PayloadHash != prepared.PayloadHash || read.Revision != 1) throw new InvalidOperationException("GET changed approved details."); }
        Pass("prepared GET recovers exact details without planner/domain dispatch");
        var approved = await Approve(item, prepared);
        if (approved.Status != "Authorized" || approved.Revision != 2 || approved.ApprovalId is null || await WithDb(db => db.Batches.CountAsync()) != beforeBatches)
            throw new InvalidOperationException("Approval created a batch or was not durably scoped.");
        Pass("explicit exact-field approval persists without domain write");

        using (var scope = baseFactory.Services.CreateScope())
        { var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(ownerId.ToString()))!; if (!(await users.RemoveFromRoleAsync(user, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Synthetic pre-execution role removal failed."); }
        await Reject("role revoked after approval cannot execute", "POST", item.Route + "/execute", Decision(approved), HttpStatusCode.Forbidden);
        using (var scope = baseFactory.Services.CreateScope())
        { var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(ownerId.ToString()))!; if (!(await users.AddToRoleAsync(user, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Synthetic pre-execution role restoration failed."); }

        var executionFault = new EnrollmentSharedAuditFault("PentaTaskBatchCreated");
        using (var failedFactory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedDomainInterceptor: executionFault))
        using (var failed = failedFactory.CreateClient())
            await Reject("required execution audit failure rolls back batch draft receipt and audit", "POST", item.Route + "/execute", Decision(approved), HttpStatusCode.ServiceUnavailable, host: failed);
        if (executionFault.Hits != 1) throw new InvalidOperationException("Execution audit fault was not reached.");
        var modelCalls = planner.Calls;
        // Deliberately discard the successful response body, then recover by GET only.
        using (var discarded = await Send("POST", item.Route + "/execute", Decision(approved))) RequireFinanceStatus(discarded, HttpStatusCode.Created, "batch execute");
        PentaBatchOperationView succeeded;
        using (var response = await Send("GET", item.Route))
        { RequireFinanceStatus(response, HttpStatusCode.OK, "batch receipt recovery"); succeeded = (await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!; }
        if (succeeded.Status != "Succeeded" || succeeded.Revision != 3 || succeeded.Receipt is not { } receipt || planner.Calls != modelCalls ||
            await WithDb(db => db.Batches.CountAsync()) != beforeBatches + 1 ||
            !await WithDb(db => db.Batches.AnyAsync(x => x.Id == receipt.BatchId && x.AcademyId == academy && x.BatchCode == "QA-TASK-Main")) ||
            !await WithDb(db => db.AuditLogs.AnyAsync(x => x.Id == receipt.AuditId && x.ActorUserId == ownerId && x.Action == "PentaTaskBatchCreated")))
            throw new InvalidOperationException("Recovered batch receipt is not backed by one real committed batch/audit.");
        Pass("discarded successful reply recovers real receipt using GET only and no model redispatch");
        using (var duplicate = await Send("POST", item.Route + "/execute", Decision(approved))) RequireFinanceStatus(duplicate, HttpStatusCode.OK, "idempotent execute retry");
        if (await WithDb(db => db.Batches.CountAsync()) != beforeBatches + 1) throw new InvalidOperationException("Retry created another batch.");
        Pass("same approved request retry returns original outcome without another batch");
        await Reject("different request cannot replay committed plan step", "POST", item.Route.Replace(item.Request.ToString(), Guid.NewGuid().ToString()) + "/prepare", Preparation(), HttpStatusCode.Conflict);
        await Reject("approval substitution cannot recover execution", "POST", item.Route + "/execute", Decision(approved) with { ApprovalId = Guid.NewGuid() }, HttpStatusCode.Conflict);
        var readFault = new EnrollmentSharedAuditFault("PentaTaskBatchRecovered");
        using (var failedFactory = new QaApiFactory(manifest, flags, isolatedTaskPlanner: planner, isolatedDomainInterceptor: readFault))
        using (var failed = failedFactory.CreateClient())
            await Reject("required GET audit failure returns503 without changing outcome", "GET", item.Route, null, HttpStatusCode.ServiceUnavailable, host: failed);
        if (readFault.Hits != 1) throw new InvalidOperationException("GET audit fault was not reached.");

        var savedBody = await WithDb(db => db.PentaOnboardingDrafts.Where(x => x.SessionId == item.Session).Select(x => x.ProtectedBody).SingleAsync());
        await WithDb(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == item.Session)).ProtectedBody += "!"; return await db.SaveChangesAsync(); });
        await Reject("tampered protected receipt refuses recovery", "GET", item.Route, null, HttpStatusCode.Conflict);
        await WithDb(async db => { (await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == item.Session)).ProtectedBody = savedBody; return await db.SaveChangesAsync(); });
        using (var scope = baseFactory.Services.CreateScope())
        { var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(ownerId.ToString()))!; if (!(await users.RemoveFromRoleAsync(user, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Synthetic role removal failed."); }
        await Reject("current stored role revocation blocks receipt", "GET", item.Route, null, HttpStatusCode.Forbidden);
        using (var scope = baseFactory.Services.CreateScope())
        { var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(); var user = (await users.FindByIdAsync(ownerId.ToString()))!; if (!(await users.AddToRoleAsync(user, "AcademyAdmin")).Succeeded) throw new InvalidOperationException("Synthetic role restoration failed."); }
        using (var scope = baseFactory.Services.CreateScope())
        { var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == ownerId)).IsActive = false; await db.SaveChangesAsync(); }
        await Reject("current actor inactivity blocks receipt", "GET", item.Route, null, HttpStatusCode.Forbidden);
        using (var scope = baseFactory.Services.CreateScope())
        { var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == ownerId)).IsActive = true; await db.SaveChangesAsync(); }
        using (var scope = baseFactory.Services.CreateScope())
        { var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == ownerId)).AcademyId = foreign; await db.SaveChangesAsync(); }
        await Reject("current actor tenant change blocks receipt", "GET", item.Route, null, HttpStatusCode.Forbidden);
        using (var scope = baseFactory.Services.CreateScope())
        { var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>(); (await db.Users.SingleAsync(x => x.Id == ownerId)).AcademyId = academy; await db.SaveChangesAsync(); }
        var modules = await WithDb(db => db.Academies.Where(x => x.Id == academy).Select(x => x.EnabledModulesJson).SingleAsync());
        await WithDb(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).EnabledModulesJson = "[]"; return await db.SaveChangesAsync(); });
        await Reject("current subscription removal blocks receipt", "GET", item.Route, null, HttpStatusCode.Forbidden);
        await WithDb(async db => { (await db.Academies.SingleAsync(x => x.Id == academy)).EnabledModulesJson = modules; return await db.SaveChangesAsync(); });

        var cancelledCase = await Draft("Cancel"); var cancelView = await Prepare(cancelledCase);
        using (var response = await Send("POST", cancelledCase.Route + "/cancel", Decision(cancelView)))
        { RequireFinanceStatus(response, HttpStatusCode.OK, "batch cancellation"); if ((await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!.Status != "Cancelled") throw new InvalidOperationException("Cancellation not durable."); }
        Pass("cancelled unexecuted operation creates no batch");
        planner.Kind = "edit"; planner.Name = "Synthetic corrected cancellation";
        using (var response = await Send("POST", root + $"/{cancelledCase.Session}/turns", new PentaTaskTurnInput(Guid.NewGuid(), 1, "Correct the batch name."))) RequireFinanceStatus(response, HttpStatusCode.Created, "edit after cancellation");
        Pass("cancelled draft permits a later conversation correction");
        await Reject("old operation cannot approve after conversation correction", "POST", cancelledCase.Route + "/approve", Decision(cancelView, true), HttpStatusCode.Conflict);
        planner.OmitCourse = true; var missing = await Draft("Missing");
        await Reject("missing course requires collection rather than guessed reference", "POST", missing.Route + "/prepare", Preparation(), HttpStatusCode.BadRequest); planner.OmitCourse = false;
        var otherCourse = new ProgramCourse { AcademyId = foreign, Name = "Synthetic protected foreign course" };
        var otherTeacher = new Teacher { AcademyId = foreign, FirstName = "Synthetic", LastName = "Foreign protected" };
        var otherBranch = new Branch { AcademyId = foreign, Name = "Synthetic protected foreign branch" };
        await WithDb(async db => { db.AddRange(otherCourse, otherTeacher, otherBranch); return await db.SaveChangesAsync(); });
        planner.Course = otherCourse.Id; var badCourse = await Draft("ForeignCourse");
        await Reject("protected batch refuses foreign course reference", "POST", badCourse.Route + "/prepare", Preparation(), HttpStatusCode.BadRequest); planner.Course = course;
        planner.Teacher = otherTeacher.Id; var badTeacher = await Draft("ForeignTeacher");
        await Reject("protected batch refuses foreign teacher reference", "POST", badTeacher.Route + "/prepare", Preparation(), HttpStatusCode.BadRequest); planner.Teacher = null;
        planner.Branch = otherBranch.Id; var badBranch = await Draft("ForeignBranch");
        await Reject("protected batch refuses foreign branch reference", "POST", badBranch.Route + "/prepare", Preparation(), HttpStatusCode.BadRequest); planner.Branch = null;
        var ownTeacher = new Teacher { AcademyId = academy, FirstName = "Synthetic", LastName = "Review teacher" };
        var ownBranch = new Branch { AcademyId = academy, Name = "Synthetic review campus" };
        await WithDb(async db => { db.AddRange(ownTeacher, ownBranch); return await db.SaveChangesAsync(); });
        planner.Teacher = ownTeacher.Id; planner.Branch = ownBranch.Id;
        var labelled = await Draft("Labels"); var labelledPrepared = await Prepare(labelled);
        var expectedLabels = new PentaBatchReferenceLabels(courseName, ownBranch.Name, ownTeacher.FirstName + " " + ownTeacher.LastName);
        if (labelledPrepared.Labels != expectedLabels || labelledPrepared.Details.TeacherId != ownTeacher.Id || labelledPrepared.Details.BranchId != ownBranch.Id)
            throw new InvalidOperationException("Review labels are not backed by the exact current academy references.");
        Pass("host resolves course branch and teacher labels while retaining exact IDs");
        // Preserve the original envelope binding and only remove the newly optional
        // display snapshot, reproducing an authentic pre-label protected draft.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            var row = await db.PentaOnboardingDrafts.SingleAsync(x => x.SessionId == labelled.Session);
            var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("academy.task-batch-create.v1",
                row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
                FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
            var original = JsonNode.Parse(protector.Unprotect(row.ProtectedBody))!.AsObject();
            if (!original.Remove("Labels")) throw new InvalidOperationException("Legacy label fixture did not remove its snapshot.");
            row.ProtectedBody = protector.Protect(original.ToJsonString()); await db.SaveChangesAsync();
        }
        using (var read = await Send("GET", labelled.Route))
        { RequireFinanceStatus(read, HttpStatusCode.OK, "legacy protected batch recovery"); var value = (await read.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
            if (value.Labels != expectedLabels || value.Revision != labelledPrepared.Revision || value.PayloadHash != labelledPrepared.PayloadHash)
                throw new InvalidOperationException("Legacy batch recovery failed to add scoped labels without changing approval identity."); }
        Pass("legacy encrypted draft recovers scoped labels without changing revision or payload digest");
        await WithDb(async db => { (await db.Courses.SingleAsync(x => x.Id == course)).Name = "Renamed course after review";
            (await db.Teachers.SingleAsync(x => x.Id == ownTeacher.Id)).LastName = "Renamed teacher after review";
            (await db.Branches.SingleAsync(x => x.Id == ownBranch.Id)).Name = "Renamed campus after review"; return await db.SaveChangesAsync(); });
        var callsAtReview = planner.Calls;
        using (var read = await Send("GET", labelled.Route))
        { RequireFinanceStatus(read, HttpStatusCode.OK, "label snapshot recovery"); var value = (await read.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
            if (value.Labels != expectedLabels || value.PayloadHash != labelledPrepared.PayloadHash || value.Revision != labelledPrepared.Revision || planner.Calls != callsAtReview)
                throw new InvalidOperationException("GET replaced reviewed labels or dispatched the planner."); }
        Pass("GET recovery preserves protected review names after reference renames without planner redispatch");
        var labelledApproved = await Approve(labelled, labelledPrepared);
        if (labelledApproved.Labels != expectedLabels) throw new InvalidOperationException("Approval changed protected reference labels.");
        using (var saved = await Send("POST", labelled.Route + "/execute", Decision(labelledApproved)))
        { RequireFinanceStatus(saved, HttpStatusCode.Created, "labelled batch execution"); var value = (await saved.Content.ReadFromJsonAsync<PentaBatchOperationView>())!;
            if (value.Labels != expectedLabels || value.Receipt is null || !await WithDb(db => db.Batches.AnyAsync(x => x.Id == value.Receipt.BatchId && x.CourseId == course && x.TeacherId == ownTeacher.Id && x.BranchId == ownBranch.Id)))
                throw new InvalidOperationException("Labelled batch did not save the reviewed record IDs."); }
        Pass("approval and real save preserve reviewed label snapshot and exact referenced records");
        await Reject("labelled receipt cannot disclose names to another actor", "GET", labelled.Route, null, HttpStatusCode.NotFound, other);
        await Reject("labelled receipt cannot disclose names across tenants", "GET", labelled.Route.Replace(academy.ToString(), foreign.ToString()), null, HttpStatusCode.Forbidden);
        planner.Teacher = null; planner.Branch = null;
        var expires = await Draft("Expiry"); var expiresPrepared = await Prepare(expires); var expiresApproved = await Approve(expires, expiresPrepared);
        clock.Value = clock.Value.AddMinutes(11);
        await Reject("expired approval cannot execute", "POST", expires.Route + "/execute", Decision(expiresApproved), HttpStatusCode.Gone);
        var callsAtExpiry = planner.Calls;
        using (var response = await Send("GET", item.Route))
        {
            RequireFinanceStatus(response, HttpStatusCode.OK, "completed receipt after approval expiry");
            if ((await response.Content.ReadFromJsonAsync<PentaBatchOperationView>())!.Receipt != succeeded.Receipt || planner.Calls != callsAtExpiry)
                throw new InvalidOperationException("Approval expiry damaged completed receipt recovery.");
        }
        Pass("completed receipt remains GET-recoverable after its approval expiry");
        clock.Value = clock.Value.AddMinutes(-11);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var raced = await Draft("Race" + attempt); var preview = await Prepare(raced); var approvedRace = await Approve(raced, preview);
            var before = await WithDb(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskBatchCreated" || x.Action == "POST Batches"));
            var pair = await Task.WhenAll(Send("POST", raced.Route + "/execute", Decision(approvedRace)), Send("POST", $"/api/academies/{academy}/batches", preview.Details));
            using (pair[0]) using (pair[1])
                if (!pair.Select(x => (int)x.StatusCode).Order().SequenceEqual(new[] { 201, 400 })) throw new InvalidOperationException("Mixed protected/Manual batch race requires201/400, no429.");
            if (await WithDb(db => db.Batches.CountAsync(x => x.AcademyId == academy && x.BatchCode == preview.Details.BatchCode)) != 1 ||
                await WithDb(db => db.AuditLogs.CountAsync(x => x.Action == "PentaTaskBatchCreated" || x.Action == "POST Batches")) != before + 1)
                throw new InvalidOperationException("Mixed protected/Manual race did not keep one batch and one creation audit.");
            Pass($"mixed protected/Manual race {attempt}:201/400, one batch/audit, no429");
        }
        if (ledger != await Ledger()) throw new InvalidOperationException("Protected batch workflow changed learner/enrollment/financial rows.");
        Pass("learner enrollment and financial rows unchanged");
        Console.WriteLine($"PASS: TASKBATCH REGRESSION {count}/{count};5/5 mixed protected/Manual races; scripted planner only.");
    }
}
