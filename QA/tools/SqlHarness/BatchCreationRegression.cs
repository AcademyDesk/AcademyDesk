using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Domain.Identity;
using AcademyDesk.Api.Infrastructure;
using AcademyDesk.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

internal static partial class SqlHarnessEntryPoint
{
    private static async Task VerifyBatchCreationSharedAsync(QaApiFactory factory, HttpClient client, QaRunManifest manifest)
    {
        if (typeof(BatchCreationService).Assembly.GetType("AcademyDesk.Api.Intelligence.Penta.AcademyReadContext") is not null)
            throw new InvalidOperationException("Source-only SQL artifact includes the unrelated local DTO.");
        async Task<T> WithDb<T>(Func<AcademyDeskDbContext, Task<T>> work)
        {
            using var scope = factory.Services.CreateScope();
            return await work(scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>());
        }
        var academy = await WithDb(db => db.Academies.Where(x => x.Name == "Synthetic Academy A").Select(x => x.Id).SingleAsync());
        var foreign = await WithDb(db => db.Academies.Where(x => x.Name == "Synthetic Academy B").Select(x => x.Id).SingleAsync());
        var course = await WithDb(db => db.Courses.Where(x => x.AcademyId == academy).Select(x => x.Id).SingleAsync());
        var otherCourse = new ProgramCourse { AcademyId = foreign, Name = "Synthetic foreign batch course" };
        var otherTeacher = new Teacher { AcademyId = foreign, FirstName = "Synthetic", LastName = "Foreign batch teacher" };
        var foreignCourse = otherCourse.Id;
        var foreignTeacher = otherTeacher.Id;
        var foreignBranch = new Branch { AcademyId = foreign, Name = "Synthetic foreign batch location" };
        await WithDb(async db => { db.AddRange(otherCourse, otherTeacher, foreignBranch); return await db.SaveChangesAsync(); });
        var actor = await CreateAccessActorAsync(factory, "qa-batch-shared@example.invalid", "AcademyAdmin", academy);
        var admin = await LoginAsync(client, "qa-batch-shared@example.invalid", "Synthetic!39Ab");
        var teacher = await LoginAsync(client, "qa-teacher-a@example.invalid", "Synthetic!39Ab");
        var platformActor = await CreateAccessActorAsync(factory, "qa-batch-shared-platform@example.invalid", "AcademyAdmin", academy);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByIdAsync(platformActor.ToString()))!;
            user.IsPlatformOwner = true;
            if (!(await users.UpdateAsync(user)).Succeeded) throw new InvalidOperationException("Synthetic batch platform setup failed.");
        }
        var platform = await LoginAsync(client, "qa-batch-shared-platform@example.invalid", "Synthetic!39Ab");
        client.DefaultRequestHeaders.Authorization = null;
        var count = 0;
        void Pass(string name) { count++; Console.WriteLine("PASS: BATCHCREATION " + name); }
        CreateBatchRequest Body(string code) => new($" Synthetic class {code.Trim()} ", code, course, null, null, 12, 0, null, null, null, null, null, null, null);
        async Task<HttpResponseMessage> Post(HttpClient host, CreateBatchRequest body, string? token, Guid? tenant = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/academies/{tenant ?? academy}/batches") { Content = JsonContent.Create(body) };
            if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await host.SendAsync(request);
        }
        async Task<string> State() => await WithDb(async db => JsonSerializer.Serialize(new {
            batches = await db.Batches.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            audit = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync()
        }));
        async Task<string> Ledger() => await WithDb(async db => JsonSerializer.Serialize(new {
            students = await db.Students.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            enrollments = await db.Enrollments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            invoices = await db.Invoices.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
            payments = await db.Payments.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync()
        }));
        var ledger = await Ledger();
        var beforeUnguarded = await State();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            var outcome = await new BatchCreationService(db).CreateAsync(academy, Body("QA-B-UNGUARDED"), default);
            if (outcome.HttpStatus != 503 || outcome.Batch is not null) throw new InvalidOperationException("Shared SQL service accepted an unauditable transaction boundary.");
        }
        if (beforeUnguarded != await State()) throw new InvalidOperationException("Unguarded shared batch call changed rows/audit.");
        Pass("shared SQL service refuses missing host transaction before writing");
        async Task Reject(string name, CreateBatchRequest body, HttpStatusCode expected, string? token, Guid? tenant = null)
        {
            var before = await State();
            using var response = await Post(client, body, token, tenant);
            RequireFinanceStatus(response, expected, name);
            if (before != await State()) throw new InvalidOperationException("Rejected batch operation changed rows/audit.");
            Pass(name);
        }
        await Reject("anonymous refusal", Body("QA-B-ANON"), HttpStatusCode.Unauthorized, null);
        await Reject("teacher refusal", Body("QA-B-TEACHER"), HttpStatusCode.Forbidden, teacher);
        await Reject("cross-tenant refusal", Body("QA-B-FOREIGN"), HttpStatusCode.Forbidden, admin, foreign);
        await Reject("foreign course refusal", Body("QA-B-COURSE") with { CourseId = foreignCourse }, HttpStatusCode.BadRequest, admin);
        await Reject("foreign teacher refusal", Body("QA-B-TEACH") with { TeacherId = foreignTeacher }, HttpStatusCode.BadRequest, admin);
        await Reject("foreign branch refusal", Body("QA-B-BRANCH") with { BranchId = foreignBranch.Id }, HttpStatusCode.BadRequest, admin);
        var auditCount = await WithDb(db => db.AuditLogs.CountAsync());
        using (var response = await Post(client, Body(" QA-B-OPTIONAL "), admin))
        {
            RequireFinanceStatus(response, HttpStatusCode.Created, "Manual optional creation");
            var saved = (await response.Content.ReadFromJsonAsync<BatchSummary>())!;
            var row = await WithDb(db => db.Batches.AsNoTracking().SingleAsync(x => x.Id == saved.Id));
            if (row.Name != "Synthetic class QA-B-OPTIONAL" || row.BatchCode != "QA-B-OPTIONAL" || row.TeacherId is not null || row.BranchId is not null ||
                row.MeetingLink is not null || row.RoomName is not null || row.DeliveryMode != "InPerson" || row.SessionMinutes != 60 ||
                response.Headers.Location?.ToString() != $"/api/academies/{academy}/batches/{row.Id}")
                throw new InvalidOperationException("Manual optional creation wire/defaults mismatch.");
        }
        if (await WithDb(db => db.AuditLogs.CountAsync()) != auditCount + 1 ||
            await WithDb(db => db.AuditLogs.CountAsync(x => x.Action == "POST Batches" && x.ActorUserId == actor && x.AcademyId == academy)) != 1)
            throw new InvalidOperationException("Manual batch/audit did not commit together.");
        Pass("Manual optional-null wire/defaults and current-actor mandatory audit");
        await Reject("trimmed sequential duplicate refusal", Body("QA-B-OPTIONAL"), HttpStatusCode.BadRequest, admin);
        await Reject("Manual existing unique-name constraint returns400 instead of500",
            Body("QA-B-NAME-OTHER") with { Name = Body("QA-B-OPTIONAL").Name }, HttpStatusCode.BadRequest, admin);
        var beforeName = await State();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await new BatchCreationService(db).CreateAsync(academy,
                Body("QA-B-NAME-SHARED") with { Name = Body("QA-B-OPTIONAL").Name }, default);
            if (result.HttpStatus != 400 || result.Error != "That batch name is already in use.")
                throw new InvalidOperationException("Shared batch duplicate name did not return the domain rejection.");
            await transaction.CommitAsync();
        }
        if (beforeName != await State()) throw new InvalidOperationException("Shared duplicate-name refusal changed rows/audit.");
        Pass("shared existing unique-name constraint returns400 without writes");

        // Controlled internal domain calls are not exposed AI tools or proof of AI authorization.
        // The caller owns its transaction/audit; verify disposal and audit faults undo the saved batch.
        var beforeRollback = await State();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await new BatchCreationService(db).CreateAsync(academy, Body("QA-B-ROLLBACK"), default);
            if (result.HttpStatus != 201 || db.Database.CurrentTransaction?.TransactionId != transaction.TransactionId)
                throw new InvalidOperationException("Shared batch creation failed or replaced caller transaction.");
        }
        if (beforeRollback != await State()) throw new InvalidOperationException("Shared service committed the caller transaction.");
        Pass("shared service preserves caller transaction and rollback");
        var fault = new EnrollmentSharedAuditFault("POST Batches");
        using (var faultyFactory = new QaApiFactory(manifest, isolatedDomainInterceptor: fault))
        using (var faulty = faultyFactory.CreateClient())
        {
            using var response = await Post(faulty, Body("QA-B-AUDIT"), admin);
            RequireFinanceStatus(response, HttpStatusCode.InternalServerError, "Manual batch audit fault");
        }
        if (fault.Hits != 1 || beforeRollback != await State()) throw new InvalidOperationException("Manual batch survived audit failure.");
        Pass("mandatory Manual audit failure rolls back batch and audit");

        var directFault = new EnrollmentSharedAuditFault("SyntheticSharedBatchCreated");
        using (var faultyFactory = new QaApiFactory(manifest, isolatedDomainInterceptor: directFault))
        using (var scope = faultyFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await new BatchCreationService(db).CreateAsync(academy, Body("QA-B-SHARED-AUDIT"), default);
            if (result.HttpStatus != 201) throw new InvalidOperationException("Shared batch audit fixture failed.");
            db.AuditLogs.Add(new AuditLog { AcademyId = academy, ActorUserId = actor, EntityType = "Batch", EntityId = result.Batch!.Id, Action = "SyntheticSharedBatchCreated" });
            try { await db.SaveChangesAsync(); throw new InvalidOperationException("Shared audit fault not reached."); }
            catch (InvalidOperationException) when (directFault.Hits == 1) { }
        }
        if (directFault.Hits != 1 || beforeRollback != await State()) throw new InvalidOperationException("Shared batch survived caller audit failure.");
        Pass("shared caller audit failure rolls back already-saved batch");

        var platformBody = Body("QA-B-PLATFORM") with { CourseId = foreignCourse };
        var beforePlatformAudits = await WithDb(db => db.AuditLogs.CountAsync());
        using (var response = await Post(client, platformBody, platform, foreign))
            RequireFinanceStatus(response, HttpStatusCode.Created, "platform batch creation");
        if (await WithDb(db => db.Batches.CountAsync(x => x.AcademyId == foreign && x.BatchCode == "QA-B-PLATFORM")) != 1 ||
            await WithDb(db => db.AuditLogs.CountAsync()) != beforePlatformAudits + 1 ||
            await WithDb(db => db.AuditLogs.CountAsync(x => x.Action == "POST Batches" && x.ActorUserId == platformActor && x.AcademyId == foreign)) != 1)
            throw new InvalidOperationException("Platform batch creation did not persist exact tenant/actor audit.");
        Pass("platform cross-academy batch creation is atomic and audited");
        var beforePlatformFailure = await State();
        var platformFault = new EnrollmentSharedAuditFault("POST Batches");
        using (var faultyFactory = new QaApiFactory(manifest, isolatedDomainInterceptor: platformFault))
        using (var faulty = faultyFactory.CreateClient())
        {
            using var response = await Post(faulty, Body("QA-B-PLATFORM-FAULT") with { CourseId = foreignCourse }, platform, foreign);
            RequireFinanceStatus(response, HttpStatusCode.InternalServerError, "platform audit failure");
        }
        if (platformFault.Hits != 1 || beforePlatformFailure != await State()) throw new InvalidOperationException("Platform batch survived audit failure.");
        Pass("platform mandatory audit failure rolls back batch");

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var code = $"QA-B-RACE-{attempt}";
            var beforeAudits = await WithDb(db => db.AuditLogs.CountAsync());
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<int> InternalCreate()
            {
                await gate.Task;
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AcademyDeskDbContext>();
                await using var transaction = await db.Database.BeginTransactionAsync();
                var result = await new BatchCreationService(db).CreateAsync(academy, Body(code), default);
                if (result.HttpStatus == 201)
                {
                    db.AuditLogs.Add(new AuditLog { AcademyId = academy, ActorUserId = actor, EntityType = "Batch", EntityId = result.Batch!.Id, Action = "SyntheticSharedBatchCreated" });
                    await db.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                else if (result.HttpStatus != 400 || result.Error != "That batch code is already in use.")
                    throw new InvalidOperationException("Shared batch contention returned unexpected status/message.");
                return result.HttpStatus;
            }
            async Task<int> ManualCreate()
            {
                await gate.Task;
                using var response = await Post(client, Body(" " + code + " "), admin);
                if (response.StatusCode == HttpStatusCode.BadRequest &&
                    !(await response.Content.ReadAsStringAsync()).Contains("That batch code is already in use.", StringComparison.Ordinal))
                    throw new InvalidOperationException("Manual batch contention returned another rejection.");
                return (int)response.StatusCode;
            }
            var manual = ManualCreate(); var shared = InternalCreate(); gate.SetResult();
            var statuses = await Task.WhenAll(manual, shared);
            if (!statuses.Order().SequenceEqual(new[] { 201, 400 }) ||
                await WithDb(db => db.Batches.CountAsync(x => x.AcademyId == academy && x.BatchCode == code)) != 1 ||
                await WithDb(db => db.AuditLogs.CountAsync()) != beforeAudits + 1)
                throw new InvalidOperationException("Concurrent Manual/shared batch must store exactly one batch and one audit, statuses201/400, no429.");
            Pass($"mixed Manual/shared SQL race {attempt}: 201/400, one batch, one audit, no429");
            await Task.Delay(650);
        }
        if (ledger != await Ledger()) throw new InvalidOperationException("Batch creation changed learners/enrollments/financial rows.");
        Pass("learner/enrollment/ledger rows unchanged");
        Console.WriteLine($"PASS: BATCHCREATION REGRESSION {count}/{count}; 5/5 mixed SQL races; no model dispatch or adapter activation.");
    }
}
