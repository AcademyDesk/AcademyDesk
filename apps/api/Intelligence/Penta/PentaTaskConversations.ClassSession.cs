using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;
using AcademyDesk.Api.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskClassPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskClassDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaTaskClassLabels(string Batch, string? Teacher, string? Branch);
public sealed record PentaTaskClassReceipt(Guid ReceiptId, Guid AuditId, ClassSessionSummary Session, DateTime CompletedAtUtc);
public sealed record PentaTaskClassView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    string Tool, ClassSessionSummary Plan, PentaTaskClassLabels Labels, Guid? ApprovalId, PentaTaskClassReceipt? Receipt);

public sealed partial class PentaTaskConversations
{
    internal enum ClassTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private const string ClassTaskPurpose = "academy.task-class-session.v1";
    private const string ClassTaskPrefix = "TaskClass";
    private const string ClassTaskAudit = "PentaTaskClassSessionSaved";
    private sealed record ClassTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, string Tool, ClassSessionSummary Plan,
        ClassSessionSnapshot? Source, bool? FollowsBatchTeacher, PentaTaskClassLabels Labels,
        Guid? ApprovalId = null, PentaTaskClassReceipt? Receipt = null);
    private sealed record ClassTaskAssessment(int Status, ClassSessionSummary? Plan = null,
        ClassSessionSnapshot? Source = null, bool? FollowsBatchTeacher = null, PentaTaskClassLabels? Labels = null, string? Error = null);

    internal async Task<PentaConversationOutcome> ClassTaskAsync(ClassTaskAction action, string tool,
        ClaimsPrincipal principal, Guid academy, Guid conversation, Guid request, PentaTaskClassPreparation? preparation,
        PentaTaskClassDecision? decision, CancellationToken token)
    {
        if (!access.ClassSessionsEnabled || tool == PentaTaskCatalog.ClassReschedule && !access.ClassReschedulingEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (tool is not (PentaTaskCatalog.ClassCreate or PentaTaskCatalog.ClassReschedule) || conversation == Guid.Empty || request == Guid.Empty ||
            action == ClassTaskAction.Prepare && (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
                string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is ClassTaskAction.Approve or ClassTaskAction.Execute or ClassTaskAction.Cancel &&
                (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token); // Same academy row lock held by Manual scheduling.
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(tool)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return ClassTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var scheduler = new ClassSessionSchedulingService(db);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            ClassTaskPurpose, academy, authority.ActorId, conversation, request, tool })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != ClassTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return ClassTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != tool) return ClassTaskChanged();
            var assessed = await AssessClassTask(academy, tool, BatchPayload(plan, step.Id, authority.Tools, committed), scheduler, token);
            if (assessed.Plan is not { } details) return new(assessed.Status, Error: assessed.Error);
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = TaskSourceHash(plan, step, authority.Tools, committed) ?? throw new InvalidOperationException("Class source unavailable.");
            var expiry = new[] { session.ExpiresAtUtc, Now.AddMinutes(10), details.StartUtc, assessed.Source?.Summary.StartUtc ?? details.StartUtc }.Min();
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = ClassTaskPrefix + "Prepared", ProtectedBody = "", ExpiresAtUtc = expiry, CreatedAtUtc = Now };
            var body = new ClassTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source, "", tool,
                details, assessed.Source, assessed.FollowsBatchTeacher, assessed.Labels!);
            body = body with { PayloadHash = ClassTaskDigest(body) };
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StoreClassTask(row, body, request, "PentaTaskClassSessionPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenClassTask(row);
        if (stored is null || stored.Tool != tool) return ClassTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != ClassTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != tool || current.Revision != stored.StepRevision ||
            stored.SourceHash != TaskSourceHash(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return ClassTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return ClassTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == ClassTaskAction.Execute && row.Status == ClassTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return ClassTaskChanged();
        if (action is ClassTaskAction.Read or ClassTaskAction.Prepare || action == ClassTaskAction.Execute && row.Status == ClassTaskPrefix + "Succeeded")
        {
            if (action == ClassTaskAction.Execute && (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId) ||
                stored.Receipt is not null && !await ClassTaskReceiptExists(row, stored, token)) return ClassTaskChanged();
            var recovered = await StoreClassTask(row, stored, request, "PentaTaskClassSessionRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == ClassTaskPrefix + "Cancelled") return ClassTaskChanged();
        if (action == ClassTaskAction.Cancel)
        {
            if (row.Status == ClassTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return ClassTaskChanged();
            row.Status = ClassTaskPrefix + "Cancelled"; row.Revision++;
        }
        else
        {
            if (action == ClassTaskAction.Approve && (row.Status != ClassTaskPrefix + "Prepared" || decision!.Intent != ClassTaskIntent(tool) || decision.ApprovalId is not null) ||
                action == ClassTaskAction.Execute && (row.Status != ClassTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null)) return ClassTaskChanged();
            var checkedPlan = await AssessClassTask(academy, tool, BatchPayload(plan, current.Id, authority.Tools, committed), scheduler, token);
            if (checkedPlan.Plan is null) return new(checkedPlan.Status, Error: checkedPlan.Error);
            if (checkedPlan.Plan != stored.Plan || checkedPlan.Source != stored.Source || checkedPlan.FollowsBatchTeacher != stored.FollowsBatchTeacher)
                return new(409, Error: "The class or its assignments changed since review. Prepare a new request.");
            if (action == ClassTaskAction.Approve)
            {
                row.Status = ClassTaskPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
            }
            else
            {
                var saved = await scheduler.SaveAsync(academy, checkedPlan.Plan, token, checkedPlan.FollowsBatchTeacher);
                if (saved.Id == Guid.Empty || saved != (stored.Plan with { Id = saved.Id }) || stored.Source is not null && saved.Id != stored.Source.Summary.Id)
                    throw new InvalidOperationException("Scheduling returned an inconsistent result.");
                row.Status = ClassTaskPrefix + "Succeeded"; row.Revision++;
                stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), saved, Now) };
            }
        }
        var audit = action switch { ClassTaskAction.Approve => "PentaTaskClassSessionApproved", ClassTaskAction.Cancel => "PentaTaskClassSessionCancelled", _ => ClassTaskAudit };
        var result = await StoreClassTask(row, stored, request, audit, action == ClassTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return result;
    }

    private async Task<ClassTaskAssessment> AssessClassTask(Guid academy, string tool, string? payload, ClassSessionSchedulingService scheduler, CancellationToken token)
    {
        if (payload is null || PentaClassSessionFields.Read(payload) is not { } input ||
            (tool == PentaTaskCatalog.ClassCreate) != (input.Create is not null))
            return new(400, Error: "Select the batch or existing class, explicit UTC start/end, delivery mode and the appropriate room or HTTPS meeting link.");
        await scheduler.LockAsync(academy, token);
        var result = input.Create is { } create ? await scheduler.PlanCreateAsync(academy, create, token)
            : await scheduler.PlanUpdateAsync(academy, input.Move!.SessionId, input.Move.Request, token);
        if (result.Plan is not { } plan) return new(result.Status, Error: result.Error);
        if (plan.StartUtc <= Now) return new(400, Error: "Choose a future class time.");
        if (input.Move is not null && (result.Source is not { } source || !string.Equals(source.Summary.Status, "Scheduled", StringComparison.OrdinalIgnoreCase) || source.Summary.StartUtc <= Now))
            return new(409, Error: "Only a future scheduled class can be moved.");
        if (result.Source?.Summary == plan) return new(400, Error: "Choose a different time or location.");
        var batch = await db.Batches.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == plan.BatchId).Select(x => x.Name).SingleOrDefaultAsync(token);
        var teacher = plan.TeacherId is { } teacherId ? await db.Teachers.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == teacherId).Select(x => x.FirstName + " " + x.LastName).SingleOrDefaultAsync(token) : null;
        var branch = plan.BranchId is { } branchId ? await db.Branches.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == branchId).Select(x => x.Name).SingleOrDefaultAsync(token) : null;
        if (batch is null || plan.TeacherId.HasValue && teacher is null || plan.BranchId.HasValue && branch is null) return new(409, Error: "The class references could not be verified.");
        return new(200, plan, result.Source, result.FollowsBatchTeacher, new(batch, teacher, branch));
    }
    private static string ClassTaskIntent(string tool) => tool == PentaTaskCatalog.ClassCreate
        ? PentaClassSessionSchedulingWorkflow.ApprovalIntent : PentaClassSessionSchedulingWorkflow.RescheduleIntent;
    private static string ClassTaskDigest(ClassTaskBody body) => EnrollmentTaskHash(new {
        body.SourceHash, body.Tool, body.Plan, body.Source, body.FollowsBatchTeacher, body.Labels });
    private IDataProtector ClassTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(ClassTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private ClassTaskBody? OpenClassTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<ClassTaskBody>(ClassTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || body.Tool is not (PentaTaskCatalog.ClassCreate or PentaTaskCatalog.ClassReschedule) || body.PayloadHash != ClassTaskDigest(body)) return null;
            return row.Status switch {
                "TaskClassPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskClassAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskClassSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskClassCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> ClassTaskReceiptExists(PentaOnboardingDraft row, ClassTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && receipt.Session.Id != Guid.Empty && receipt.Session == (body.Plan with { Id = receipt.Session.Id }) &&
        (body.Source is null || receipt.Session.Id == body.Source.Summary.Id) &&
        await db.ClassSessions.AsNoTracking().AnyAsync(x => x.Id == receipt.Session.Id && x.AcademyId == row.AcademyId && x.BatchId == body.Plan.BatchId, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId && x.ActorUserId == row.ActorUserId &&
            x.EntityId == row.Id && x.EntityType == "PentaTaskClassSessionDraft" && x.Action == ClassTaskAudit, token);
    private async Task<PentaConversationOutcome> StoreClassTask(PentaOnboardingDraft row, ClassTaskBody body, Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = ClassTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected class operation bound exceeded.");
        db.AuditLogs.Add(new AuditLog { Id = action == ClassTaskAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskClassSessionDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskClassView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision,
            row.Revision, row.Status[ClassTaskPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), body.Tool, body.Plan, body.Labels, body.ApprovalId, body.Receipt));
    }
    private static PentaConversationOutcome ClassTaskChanged() => new(409, Error: "The class request changed or could not be verified. Read the same operation before retrying.");
}
