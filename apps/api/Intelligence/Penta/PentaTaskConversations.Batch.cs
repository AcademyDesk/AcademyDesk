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
public sealed record PentaBatchPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaBatchDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaBatchReceipt(Guid ReceiptId, Guid AuditId, Guid BatchId, DateTime CompletedAtUtc);
public sealed record PentaBatchReferenceLabels(string Course, string? Branch, string? Teacher);
public sealed record PentaBatchOperationView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    CreateBatchRequest Details, Guid? ApprovalId, PentaBatchReceipt? Receipt, PentaBatchReferenceLabels? Labels = null);

public sealed partial class PentaTaskConversations
{
    private const string BatchPurpose = "academy.task-batch-create.v1";
    private const string BatchPrefix = "TaskBatch";
    private const string BatchExecutionAudit = "PentaTaskBatchCreated";
    private enum BatchAction { Prepare, Read, Approve, Execute, Cancel }
    private sealed record BatchBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string PayloadHash, CreateBatchRequest Request, Guid? ApprovalId = null, PentaBatchReceipt? Receipt = null,
        PentaBatchReferenceLabels? Labels = null);

    internal Task<PentaConversationOutcome> PrepareBatchAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaBatchPreparation? input, CancellationToken token) => BatchAsync(BatchAction.Prepare, user, academy, conversation, request, input, null, token);
    internal Task<PentaConversationOutcome> ReadBatchAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        CancellationToken token) => BatchAsync(BatchAction.Read, user, academy, conversation, request, null, null, token);
    internal Task<PentaConversationOutcome> ApproveBatchAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaBatchDecision? input, CancellationToken token) => BatchAsync(BatchAction.Approve, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> ExecuteBatchAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaBatchDecision? input, CancellationToken token) => BatchAsync(BatchAction.Execute, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> CancelBatchAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaBatchDecision? input, CancellationToken token) => BatchAsync(BatchAction.Cancel, user, academy, conversation, request, null, input, token);

    private async Task<PentaConversationOutcome> BatchAsync(BatchAction action, ClaimsPrincipal principal, Guid academy,
        Guid conversation, Guid request, PentaBatchPreparation? preparation, PentaBatchDecision? decision, CancellationToken token)
    {
        if (!access.BatchCreationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (conversation == Guid.Empty || request == Guid.Empty || action == BatchAction.Prepare &&
            (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
             string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is BatchAction.Approve or BatchAction.Execute or BatchAction.Cancel &&
            (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);

        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(PentaTaskCatalog.BatchCreate)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker) return BatchChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is { } scoped && scoped.Scope != Scope(authority, conversation)) return new(403);
        if (session.PendingRequestId is not null || state.Plan is not { } plan) return BatchChanged();
        var committed = access.ResultCoordinationEnabled ? await VerifiedTaskResults(session, plan, authority, token) : [];
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { BatchPurpose, academy, authority.ActorId, conversation, request })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != BatchAction.Prepare) return new(404);
            // The visible conversation version binds its entire protected plan.
            // Derive the internal revision when omitted; never ask a client to guess it.
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) ||
                await HasBoundTaskOperation(session, token)) return BatchChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != PentaTaskCatalog.BatchCreate) return BatchChanged();
            var payload = BatchPayload(plan, step.Id, authority.Tools, committed);
            if (PentaBatchCreationFields.Read(payload) is not { } details) return new(400, Error: "Complete the batch details, including its course, capacity and online meeting link when needed.");
            var problem = await new BatchCreationService(db).ValidateAsync(academy, details, token);
            if (problem is not null) return new(400, Error: problem);
            var labels = await ResolveBatchLabels(academy, details, token);
            if (labels is null) return BatchChanged();
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = BatchPrefix + "Prepared", ProtectedBody = "",
                ExpiresAtUtc = new[] { session.ExpiresAtUtc, Now.AddMinutes(10) }.Min(), CreatedAtUtc = Now };
            var body = new BatchBody(step.Id, plan.Revision, step.Revision, authority.Version, PentaOperationalPayload.Digest(payload!), details, Labels: labels);
            if (SealBatch(row, body).Length > 14500) return new(400, Error: "The batch details are too long to review safely.");
            db.PentaOnboardingDrafts.Add(row);
            var result = await StoreBatch(row, body, request, "PentaTaskBatchPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return result;
        }

        var stored = OpenBatch(row);
        if (stored is null) return BatchChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != BatchPrefix + "Succeeded") return new(410);
        if ((!access.ResultCoordinationEnabled && (session.Version != row.ContextVersion || plan.Revision != stored.PlanRevision)) ||
            plan.Steps.SingleOrDefault(x => x.Id == stored.StepId) is not { } current || current.Revision != stored.StepRevision ||
            !PentaOperationalPayload.MatchesDigest(BatchPayload(plan, stored.StepId, authority.Tools,
                committed.Where(x => x.StepId != stored.StepId).ToArray())!, stored.PayloadHash)) return BatchChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return BatchChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash ||
            decision.Revision != row.Revision && !(action == BatchAction.Execute && row.Status == BatchPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return BatchChanged();
        if (stored.Labels is null)
        {
            var labels = await ResolveBatchLabels(academy, stored.Request, token);
            if (labels is null) return BatchChanged();
            stored = stored with { Labels = labels };
        }

        if (action == BatchAction.Read || action == BatchAction.Prepare)
        {
            if (stored.Receipt is not null && !await BatchReceiptExists(row, stored, token)) return BatchChanged();
            var recovered = await StoreBatch(row, stored, request, "PentaTaskBatchRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == BatchPrefix + "Cancelled") return BatchChanged();
        if (action == BatchAction.Execute && row.Status == BatchPrefix + "Succeeded")
        {
            if (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId || !await BatchReceiptExists(row, stored, token)) return BatchChanged();
            var recovered = await StoreBatch(row, stored, request, "PentaTaskBatchRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (action == BatchAction.Cancel)
        {
            if (row.Status == BatchPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return BatchChanged();
            row.Status = BatchPrefix + "Cancelled"; row.Revision++;
        }
        else if (action == BatchAction.Approve)
        {
            if (row.Status != BatchPrefix + "Prepared" || decision!.Intent != "ApproveBatchCreation" || decision.ApprovalId is not null) return BatchChanged();
            var problem = await new BatchCreationService(db).ValidateAsync(academy, stored.Request, token);
            if (problem is not null) return new(400, Error: problem);
            row.Status = BatchPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
        }
        else
        {
            if (row.Status != BatchPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return BatchChanged();
            var created = await new BatchCreationService(db).CreateAsync(academy, stored.Request, token);
            if (created.HttpStatus != 201) return new(created.HttpStatus, Error: created.Error);
            row.Status = BatchPrefix + "Succeeded"; row.Revision++;
            stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), created.Batch!.Id, Now) };
        }
        var audit = action switch { BatchAction.Approve => "PentaTaskBatchApproved", BatchAction.Cancel => "PentaTaskBatchCancelled", _ => BatchExecutionAudit };
        var saved = await StoreBatch(row, stored, request, audit, action == BatchAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return saved;
    }

    // Mutable approvals remain frozen. With verified-result coordination enabled,
    // completed receipts protect their own steps without freezing unrelated work.
    private Task<bool> HasBoundTaskOperation(PentaMiniSession session, CancellationToken token) =>
        db.PentaOnboardingDrafts.AnyAsync(x => x.AcademyId == session.AcademyId && x.ActorUserId == session.ActorUserId &&
            x.SessionId == session.Id && (
            x.Status.StartsWith(BatchPrefix) && x.Status != BatchPrefix + "Cancelled" &&
            (!access.ResultCoordinationEnabled || (x.Status == BatchPrefix + "Prepared" || x.Status == BatchPrefix + "Authorized") && x.ExpiresAtUtc > Now) ||
            access.ResultCoordinationEnabled && (x.Status == EnrollmentLifecycleTaskPrefix + "Prepared" || x.Status == EnrollmentLifecycleTaskPrefix + "Authorized" ||
                x.Status == EnrollmentTaskPrefix + "Prepared" || x.Status == EnrollmentTaskPrefix + "Authorized" ||
                x.Status == StudentTaskPrefix + "Prepared" || x.Status == StudentTaskPrefix + "Authorized" ||
                x.Status == TeacherTaskPrefix + "Prepared" || x.Status == TeacherTaskPrefix + "Authorized" ||
                  x.Status == ClassTaskPrefix + "Prepared" || x.Status == ClassTaskPrefix + "Authorized" ||
                  x.Status == PaymentTaskPrefix + "Prepared" || x.Status == PaymentTaskPrefix + "Authorized") && x.ExpiresAtUtc > Now), token);

    private string? BatchPayload(PentaTaskPlan plan, string step, IReadOnlySet<string> tools, IReadOnlyList<PentaTaskHostResult>? results = null)
    {
        try { return PentaTaskPlanning.PreparePayload(plan, step, results ?? [], tools, Today); }
        catch (ArgumentException) { return null; }
    }
    private IDataProtector BatchProtector(PentaOnboardingDraft row) => protection.CreateProtector(BatchPurpose, row.Id.ToString("D"),
        row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private string SealBatch(PentaOnboardingDraft row, BatchBody body) => BatchProtector(row).Protect(JsonSerializer.Serialize(body));
    private BatchBody? OpenBatch(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<BatchBody>(BatchProtector(row).Unprotect(row.ProtectedBody));
            if (body is null) return null;
            return row.Status switch {
                "TaskBatchPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskBatchAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskBatchSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskBatchCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> BatchReceiptExists(PentaOnboardingDraft row, BatchBody body, CancellationToken token) =>
        body.Receipt is { } receipt && await db.Batches.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.Id == receipt.BatchId, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId &&
            x.ActorUserId == row.ActorUserId && x.EntityId == row.Id && x.EntityType == "PentaTaskBatchDraft" && x.Action == BatchExecutionAudit, token);

    private async Task<PentaBatchReferenceLabels?> ResolveBatchLabels(Guid academy, CreateBatchRequest details, CancellationToken token)
    {
        // Resolve display names only after current authority and protected operation
        // checks. Freeze them with the reviewed IDs, including on legacy recovery;
        // later renames cannot silently replace the text an owner approved.
        var course = await db.Courses.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == details.CourseId)
            .Select(x => x.Name).SingleOrDefaultAsync(token);
        var branch = details.BranchId is { } branchId ? await db.Branches.AsNoTracking()
            .Where(x => x.AcademyId == academy && x.Id == branchId).Select(x => x.Name).SingleOrDefaultAsync(token) : null;
        var teacher = details.TeacherId is { } teacherId ? await db.Teachers.AsNoTracking()
            .Where(x => x.AcademyId == academy && x.Id == teacherId)
            .Select(x => (x.FirstName + " " + x.LastName).Trim()).SingleOrDefaultAsync(token) : null;
        return string.IsNullOrWhiteSpace(course) || details.BranchId.HasValue && string.IsNullOrWhiteSpace(branch) ||
            details.TeacherId.HasValue && string.IsNullOrWhiteSpace(teacher) ? null : new(course, branch, teacher);
    }

    private async Task<PentaConversationOutcome> StoreBatch(PentaOnboardingDraft row, BatchBody body, Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = SealBatch(row, body); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected batch operation bound exceeded.");
        db.AuditLogs.Add(new AuditLog { Id = action == BatchExecutionAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskBatchDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaBatchOperationView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision, row.Revision,
            row.Status[BatchPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), body.Request, body.ApprovalId, body.Receipt, body.Labels));
    }
    private static PentaConversationOutcome BatchChanged() => new(409, Error: "The batch request changed or could not be verified. Read the same operation before retrying.");
}
