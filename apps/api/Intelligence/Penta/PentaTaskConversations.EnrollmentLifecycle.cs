using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;
using AcademyDesk.Api.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTaskEnrollmentLifecycleLabels(string Student, string SourceBatch, string? TargetBatch);
public sealed record PentaTaskEnrollmentLifecycleView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    PentaEnrollmentChangePreview Change, PentaTaskEnrollmentLifecycleLabels Labels, Guid? ApprovalId, PentaEnrollmentReceipt? Receipt);

public sealed partial class PentaTaskConversations
{
    internal enum EnrollmentLifecycleTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private const string EnrollmentLifecycleTaskPurpose = "academy.task-enrollment-lifecycle.v1";
    // Twenty characters plus Authorized fit the existing 30-character SQL column.
    private const string EnrollmentLifecycleTaskPrefix = "TaskEnrollmentChange";
    private const string EnrollmentLifecycleTaskAudit = "PentaTaskEnrollmentLifecycleChanged";
    private sealed record EnrollmentLifecycleTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, PentaEnrollmentChangePreview Change, string EnrollmentSourceHash,
        PentaTaskEnrollmentLifecycleLabels Labels, Guid? ApprovalId = null, PentaEnrollmentReceipt? Receipt = null);
    private sealed record EnrollmentLifecycleAssessment(int Status, PentaEnrollmentChangePreview? Change = null,
        string? SourceHash = null, PentaTaskEnrollmentLifecycleLabels? Labels = null, string? Error = null);

    internal async Task<PentaConversationOutcome> EnrollmentLifecycleTaskAsync(EnrollmentLifecycleTaskAction action, string tool,
        ClaimsPrincipal principal, Guid academy, Guid conversation, Guid request, PentaTaskEnrollmentPreparation? preparation,
        PentaTaskEnrollmentDecision? decision, CancellationToken token)
    {
        if (!access.EnrollmentLifecycleEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (tool is not (PentaEnrollmentFields.UpdateTool or PentaEnrollmentFields.TransferTool) ||
            conversation == Guid.Empty || request == Guid.Empty || action == EnrollmentLifecycleTaskAction.Prepare &&
            (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
             string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is EnrollmentLifecycleTaskAction.Approve or EnrollmentLifecycleTaskAction.Execute or EnrollmentLifecycleTaskAction.Cancel &&
            (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(tool)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return EnrollmentTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var service = new EnrollmentMutationService(db, identity);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            EnrollmentLifecycleTaskPurpose, academy, authority.ActorId, conversation, request, tool })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != EnrollmentLifecycleTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return EnrollmentTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != tool) return EnrollmentTaskChanged();
            var payload = BatchPayload(plan, step.Id, authority.Tools, committed);
            var assessed = await AssessEnrollmentLifecycle(principal, academy, tool, payload, service, token);
            if (assessed.Change is not { } change) return new(assessed.Status, Error: assessed.Error);
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = TaskSourceHash(plan, step, authority.Tools, committed)
                ?? throw new InvalidOperationException("The enrollment lifecycle source could not be verified.");
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = EnrollmentLifecycleTaskPrefix + "Prepared", ProtectedBody = "",
                ExpiresAtUtc = new[] { session.ExpiresAtUtc, Now.AddMinutes(10) }.Min(), CreatedAtUtc = Now };
            var body = new EnrollmentLifecycleTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source, "",
                change, assessed.SourceHash!, assessed.Labels!);
            body = body with { PayloadHash = EnrollmentLifecycleTaskDigest(body) };
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StoreEnrollmentLifecycleTask(row, body, request, "PentaTaskEnrollmentLifecyclePrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenEnrollmentLifecycleTask(row);
        if (stored is null || stored.Change.Tool != tool) return EnrollmentTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != EnrollmentLifecycleTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != tool || current.Revision != stored.StepRevision ||
            stored.SourceHash != TaskSourceHash(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return EnrollmentTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return EnrollmentTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == EnrollmentLifecycleTaskAction.Execute && row.Status == EnrollmentLifecycleTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return EnrollmentTaskChanged();
        if (action is EnrollmentLifecycleTaskAction.Read or EnrollmentLifecycleTaskAction.Prepare)
        {
            if (stored.Receipt is not null && !await EnrollmentLifecycleTaskReceiptExists(row, stored, token)) return EnrollmentTaskChanged();
            var recovered = await StoreEnrollmentLifecycleTask(row, stored, request, "PentaTaskEnrollmentLifecycleRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == EnrollmentLifecycleTaskPrefix + "Cancelled") return EnrollmentTaskChanged();
        if (action == EnrollmentLifecycleTaskAction.Execute && row.Status == EnrollmentLifecycleTaskPrefix + "Succeeded")
        {
            if (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId || !await EnrollmentLifecycleTaskReceiptExists(row, stored, token)) return EnrollmentTaskChanged();
            var recovered = await StoreEnrollmentLifecycleTask(row, stored, request, "PentaTaskEnrollmentLifecycleRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (action == EnrollmentLifecycleTaskAction.Cancel)
        {
            if (row.Status == EnrollmentLifecycleTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return EnrollmentTaskChanged();
            row.Status = EnrollmentLifecycleTaskPrefix + "Cancelled"; row.Revision++;
        }
        else
        {
            if (action == EnrollmentLifecycleTaskAction.Approve &&
                (row.Status != EnrollmentLifecycleTaskPrefix + "Prepared" || decision!.Intent != LifecycleTaskIntent(tool) || decision.ApprovalId is not null) ||
                action == EnrollmentLifecycleTaskAction.Execute &&
                (row.Status != EnrollmentLifecycleTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null)) return EnrollmentTaskChanged();
            var payload = BatchPayload(plan, current.Id, authority.Tools, committed);
            var checkedPlan = await AssessEnrollmentLifecycle(principal, academy, tool, payload, service, token);
            if (checkedPlan.Change is null) return new(checkedPlan.Status, Error: checkedPlan.Error);
            if (checkedPlan.SourceHash != stored.EnrollmentSourceHash || checkedPlan.Change != stored.Change)
                return new(409, Error: "The enrollment changed since review. Prepare a new request before changing it.");
            if (action == EnrollmentLifecycleTaskAction.Approve)
            {
                row.Status = EnrollmentLifecycleTaskPrefix + "Authorized"; row.Revision++;
                stored = stored with { ApprovalId = Guid.NewGuid() };
            }
            else
            {
                var change = stored.Change;
                var result = tool == PentaEnrollmentFields.UpdateTool
                    ? await service.UpdateAsync(principal, academy, change.EnrollmentId, new(change.Status, change.EndDate, change.LifecycleReason), token)
                    : await service.TransferAsync(principal, academy, change.EnrollmentId, new(change.TargetBatchId!.Value, change.TransferDate), token);
                if (result.Result is not { } changed) return new(result.HttpStatus, Error: result.Error);
                if (changed.StudentId != change.StudentId || changed.BatchId != (change.TargetBatchId ?? change.SourceBatchId) ||
                    changed.Status != change.Status || tool == PentaEnrollmentFields.UpdateTool && (changed.Id != change.EnrollmentId || changed.EndDate != change.EndDate) ||
                    tool == PentaEnrollmentFields.TransferTool && (changed.Id == change.EnrollmentId || changed.StartDate != change.TransferDate || changed.EndDate is not null))
                    throw new InvalidOperationException("The enrollment service returned an inconsistent result.");
                row.Status = EnrollmentLifecycleTaskPrefix + "Succeeded"; row.Revision++;
                stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), changed, Now) };
            }
        }
        var audit = action switch { EnrollmentLifecycleTaskAction.Approve => "PentaTaskEnrollmentLifecycleApproved",
            EnrollmentLifecycleTaskAction.Cancel => "PentaTaskEnrollmentLifecycleCancelled", _ => EnrollmentLifecycleTaskAudit };
        var saved = await StoreEnrollmentLifecycleTask(row, stored, request, audit, action == EnrollmentLifecycleTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return saved;
    }

    private async Task<EnrollmentLifecycleAssessment> AssessEnrollmentLifecycle(ClaimsPrincipal principal, Guid academy, string tool,
        string? payload, EnrollmentMutationService service, CancellationToken token)
    {
        var update = tool == PentaEnrollmentFields.UpdateTool;
        Guid enrollment; Controllers.UpdateEnrollmentRequest? status = null; Controllers.TransferEnrollmentRequest? transfer = null;
        if (update ? !PentaEnrollmentFields.TryUpdate(payload, out enrollment, out status) : !PentaEnrollmentFields.TryTransfer(payload, out enrollment, out transfer))
            return new(400, Error: "Complete the existing enrollment and requested change details before review.");
        if (await service.CurrentHostRefusalAsync(principal, academy, access.SecurityStamp(principal), token) is { } refusal) return new(refusal);
        if (!await EnrollmentAdmissionBoundary.TryLockAsync(db, academy, token)) return new(503, Error: EnrollmentAdmissionBoundary.BusyMessage);
        var operations = new EnrollmentMutationOperations(db);
        var assessed = update ? await operations.AssessUpdateAsync(academy, enrollment, status!, token)
            : await operations.AssessTransferAsync(academy, enrollment, transfer!, token);
        if (assessed.Source is not { } source) return new(assessed.HttpStatus, Error: assessed.Error);
        var student = await db.Students.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == source.StudentId)
            .Select(x => new { x.FirstName, x.LastName }).SingleOrDefaultAsync(token);
        var batch = await db.Batches.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == source.BatchId).Select(x => x.Name).SingleOrDefaultAsync(token);
        var target = transfer is null ? null : await db.Batches.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == transfer.TargetBatchId).Select(x => x.Name).SingleOrDefaultAsync(token);
        if (student is null || batch is null || transfer is not null && target is null) return new(409, Error: "The enrollment references could not be verified.");
        var change = new PentaEnrollmentChangePreview(tool, source.Id, source.StudentId, source.BatchId, source.Status, assessed.Status!,
            status?.EndDate, string.IsNullOrEmpty(status?.LifecycleReason) ? null : status.LifecycleReason, transfer?.TargetBatchId,
            transfer is null ? null : transfer.TransferDate ?? Today);
        return new(200, change, EnrollmentLifecycleSourceHash(source), new((student.FirstName + " " + student.LastName).Trim(), batch, target));
    }
    private static string EnrollmentLifecycleSourceHash(Enrollment source) => EnrollmentTaskHash(new {
        source.Id, source.StudentId, source.BatchId, source.Status, source.StartDate, source.EndDate, source.LifecycleReason });
    private static string LifecycleTaskIntent(string tool) => tool == PentaEnrollmentFields.UpdateTool
        ? PentaEnrollmentCreationWorkflow.UpdateIntent : PentaEnrollmentCreationWorkflow.TransferIntent;
    private static string EnrollmentLifecycleTaskDigest(EnrollmentLifecycleTaskBody body) => EnrollmentTaskHash(new {
        body.SourceHash, body.Change, body.EnrollmentSourceHash, body.Labels });
    private IDataProtector EnrollmentLifecycleTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(EnrollmentLifecycleTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private EnrollmentLifecycleTaskBody? OpenEnrollmentLifecycleTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<EnrollmentLifecycleTaskBody>(EnrollmentLifecycleTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || body.Change.Tool is not (PentaEnrollmentFields.UpdateTool or PentaEnrollmentFields.TransferTool) ||
                body.PayloadHash != EnrollmentLifecycleTaskDigest(body)) return null;
            return row.Status switch {
                "TaskEnrollmentChangePrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskEnrollmentChangeAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskEnrollmentChangeSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskEnrollmentChangeCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> EnrollmentLifecycleTaskReceiptExists(PentaOnboardingDraft row, EnrollmentLifecycleTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && receipt.Enrollment.StudentId == body.Change.StudentId &&
        receipt.Enrollment.BatchId == (body.Change.TargetBatchId ?? body.Change.SourceBatchId) && receipt.Enrollment.Status == body.Change.Status &&
        (body.Change.Tool == PentaEnrollmentFields.UpdateTool ? receipt.Enrollment.Id == body.Change.EnrollmentId && receipt.Enrollment.EndDate == body.Change.EndDate
            : receipt.Enrollment.Id != body.Change.EnrollmentId && receipt.Enrollment.StartDate == body.Change.TransferDate && receipt.Enrollment.EndDate is null) &&
        // Status may legitimately change later. The historical result remains bound
        // to its immutable record identities and attributed transactional audit.
        await db.Enrollments.AsNoTracking().AnyAsync(x => x.Id == receipt.Enrollment.Id && x.AcademyId == row.AcademyId &&
            x.StudentId == receipt.Enrollment.StudentId && x.BatchId == receipt.Enrollment.BatchId, token) &&
        await db.Enrollments.AsNoTracking().AnyAsync(x => x.Id == body.Change.EnrollmentId && x.AcademyId == row.AcademyId &&
            x.StudentId == body.Change.StudentId && x.BatchId == body.Change.SourceBatchId, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId &&
            x.ActorUserId == row.ActorUserId && x.EntityId == row.Id && x.EntityType == "PentaTaskEnrollmentLifecycleDraft" && x.Action == EnrollmentLifecycleTaskAudit, token);
    private async Task<PentaConversationOutcome> StoreEnrollmentLifecycleTask(PentaOnboardingDraft row, EnrollmentLifecycleTaskBody body,
        Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = EnrollmentLifecycleTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected enrollment lifecycle operation bound exceeded.");
        db.AuditLogs.Add(new AuditLog { Id = action == EnrollmentLifecycleTaskAudit ? body.Receipt!.AuditId : Guid.NewGuid(),
            AcademyId = row.AcademyId, ActorUserId = row.ActorUserId, EntityType = "PentaTaskEnrollmentLifecycleDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskEnrollmentLifecycleView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision,
            row.Revision, row.Status[EnrollmentLifecycleTaskPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), body.Change, body.Labels, body.ApprovalId, body.Receipt));
    }
}
