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
public sealed record PentaTaskEnrollmentPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskEnrollmentDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaTaskEnrollmentLabels(string Student, string Batch);
public sealed record PentaTaskEnrollmentView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    EnrollmentCreatePreview Admission, PentaTaskEnrollmentLabels Labels, Guid? ApprovalId, PentaEnrollmentReceipt? Receipt);

public sealed partial class PentaTaskConversations
{
    private const string EnrollmentTaskPurpose = "academy.task-enrollment-create.v1";
    private const string EnrollmentTaskPrefix = "TaskEnrollment";
    private const string EnrollmentTaskExecutionAudit = "PentaTaskEnrollmentCreated";
    private enum EnrollmentTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private sealed record EnrollmentTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, EnrollmentCreatePreview Admission, Guid? ApprovalId = null, PentaEnrollmentReceipt? Receipt = null);

    internal Task<PentaConversationOutcome> PrepareEnrollmentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskEnrollmentPreparation? input, CancellationToken token) => EnrollmentTaskAsync(EnrollmentTaskAction.Prepare, user, academy, conversation, request, input, null, token);
    internal Task<PentaConversationOutcome> ReadEnrollmentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        CancellationToken token) => EnrollmentTaskAsync(EnrollmentTaskAction.Read, user, academy, conversation, request, null, null, token);
    internal Task<PentaConversationOutcome> ApproveEnrollmentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskEnrollmentDecision? input, CancellationToken token) => EnrollmentTaskAsync(EnrollmentTaskAction.Approve, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> ExecuteEnrollmentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskEnrollmentDecision? input, CancellationToken token) => EnrollmentTaskAsync(EnrollmentTaskAction.Execute, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> CancelEnrollmentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskEnrollmentDecision? input, CancellationToken token) => EnrollmentTaskAsync(EnrollmentTaskAction.Cancel, user, academy, conversation, request, null, input, token);

    private async Task<PentaConversationOutcome> EnrollmentTaskAsync(EnrollmentTaskAction action, ClaimsPrincipal principal, Guid academy,
        Guid conversation, Guid request, PentaTaskEnrollmentPreparation? preparation, PentaTaskEnrollmentDecision? decision, CancellationToken token)
    {
        if (!access.EnrollmentCreationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (conversation == Guid.Empty || request == Guid.Empty || action == EnrollmentTaskAction.Prepare &&
            (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
             string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is EnrollmentTaskAction.Approve or EnrollmentTaskAction.Execute or EnrollmentTaskAction.Cancel &&
            (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(PentaEnrollmentFields.CreateTool)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return EnrollmentTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var service = new EnrollmentMutationService(db, identity);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { EnrollmentTaskPurpose, academy, authority.ActorId, conversation, request })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != EnrollmentTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return EnrollmentTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != PentaEnrollmentFields.CreateTool) return EnrollmentTaskChanged();
            var payload = BatchPayload(plan, step.Id, authority.Tools, committed);
            if (!PentaEnrollmentFields.TryCreate(payload, out var details)) return new(400, Error: "Complete the student and batch details before preparing enrollment.");
            // Reuse the deterministic domain assessment and admission lock inside
            // THIS host transaction; do not call an independently committing workflow.
            var assessed = await service.PreviewCreateAsync(principal, academy, details!, access.SecurityStamp(principal), token);
            if (assessed.Preview is not { } admission) return new(assessed.HttpStatus, Error: assessed.Error);
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = EnrollmentTaskSource(plan, step, authority.Tools, committed)
                ?? throw new InvalidOperationException("The enrollment source could not be verified.");
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = EnrollmentTaskPrefix + "Prepared", ProtectedBody = "",
                ExpiresAtUtc = new[] { session.ExpiresAtUtc, Now.AddMinutes(10) }.Min(), CreatedAtUtc = Now };
            var body = new EnrollmentTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source,
                EnrollmentTaskDigest(source, admission), admission);
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StoreEnrollmentTask(row, body, request, "PentaTaskEnrollmentPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenEnrollmentTask(row);
        if (stored is null) return EnrollmentTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != EnrollmentTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != PentaEnrollmentFields.CreateTool || current.Revision != stored.StepRevision ||
            stored.SourceHash != EnrollmentTaskSource(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return EnrollmentTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return EnrollmentTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == EnrollmentTaskAction.Execute && row.Status == EnrollmentTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return EnrollmentTaskChanged();
        if (action is EnrollmentTaskAction.Read or EnrollmentTaskAction.Prepare)
        {
            if (stored.Receipt is not null && !await EnrollmentTaskReceiptExists(row, stored, token)) return EnrollmentTaskChanged();
            var recovered = await StoreEnrollmentTask(row, stored, request, "PentaTaskEnrollmentRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == EnrollmentTaskPrefix + "Cancelled") return EnrollmentTaskChanged();
        if (action == EnrollmentTaskAction.Execute && row.Status == EnrollmentTaskPrefix + "Succeeded")
        {
            if (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId || !await EnrollmentTaskReceiptExists(row, stored, token)) return EnrollmentTaskChanged();
            var recovered = await StoreEnrollmentTask(row, stored, request, "PentaTaskEnrollmentRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (action == EnrollmentTaskAction.Cancel)
        {
            if (row.Status == EnrollmentTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return EnrollmentTaskChanged();
            row.Status = EnrollmentTaskPrefix + "Cancelled"; row.Revision++;
        }
        else if (action == EnrollmentTaskAction.Approve)
        {
            if (row.Status != EnrollmentTaskPrefix + "Prepared" || decision!.Intent != PentaEnrollmentCreationWorkflow.ApprovalIntent || decision.ApprovalId is not null) return EnrollmentTaskChanged();
            var checkedAdmission = await service.PreviewCreateAsync(principal, academy, EnrollmentTaskRequest(stored.Admission), access.SecurityStamp(principal), token);
            if (checkedAdmission.Preview != stored.Admission) return new(checkedAdmission.Preview is null ? checkedAdmission.HttpStatus : 409, Error: checkedAdmission.Error);
            row.Status = EnrollmentTaskPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
        }
        else
        {
            if (row.Status != EnrollmentTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return EnrollmentTaskChanged();
            var created = await service.CreateAsync(principal, academy, EnrollmentTaskRequest(stored.Admission), token);
            if (created.HttpStatus != 201 || created.Result is null) return new(created.HttpStatus, Error: created.Error);
            row.Status = EnrollmentTaskPrefix + "Succeeded"; row.Revision++;
            stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), created.Result, Now) };
        }
        var audit = action switch { EnrollmentTaskAction.Approve => "PentaTaskEnrollmentApproved", EnrollmentTaskAction.Cancel => "PentaTaskEnrollmentCancelled", _ => EnrollmentTaskExecutionAudit };
        var saved = await StoreEnrollmentTask(row, stored, request, audit, action == EnrollmentTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return saved;
    }

    private static CreateEnrollmentRequest EnrollmentTaskRequest(EnrollmentCreatePreview admission) =>
        new(admission.StudentId, admission.BatchId, admission.StartDate, admission.Status);
    private static string EnrollmentTaskDigest(string source, EnrollmentCreatePreview admission) =>
        EnrollmentTaskHash(new { tool = PentaEnrollmentFields.CreateTool, revision = 1, source, admission });
    private static string EnrollmentTaskHash<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    private string? EnrollmentTaskSource(PentaTaskPlan plan, PentaTaskDraft step, IReadOnlySet<string> tools, IReadOnlyList<PentaTaskHostResult> results)
    {
        try { return EnrollmentTaskHash(new {
            payload = PentaTaskPlanning.PreparePayload(plan, step.Id, results, tools, Today),
            dependencies = results.Where(x => step.Dependencies.Contains(x.StepId)).OrderBy(x => x.StepId, StringComparer.Ordinal)
                .Select(x => new { x.StepId, x.ReceiptRef }) }); }
        catch (ArgumentException) { return null; }
    }
    private IDataProtector EnrollmentTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(EnrollmentTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private EnrollmentTaskBody? OpenEnrollmentTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<EnrollmentTaskBody>(EnrollmentTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || body.PayloadHash != EnrollmentTaskDigest(body.SourceHash, body.Admission)) return null;
            return row.Status switch {
                "TaskEnrollmentPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskEnrollmentAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskEnrollmentSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskEnrollmentCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> EnrollmentTaskReceiptExists(PentaOnboardingDraft row, EnrollmentTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && receipt.Enrollment.StudentId == body.Admission.StudentId && receipt.Enrollment.BatchId == body.Admission.BatchId &&
        receipt.Enrollment.StartDate == body.Admission.StartDate && receipt.Enrollment.Status == body.Admission.Status &&
        await db.Enrollments.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.Id == receipt.Enrollment.Id &&
            x.StudentId == receipt.Enrollment.StudentId && x.BatchId == receipt.Enrollment.BatchId, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId &&
            x.ActorUserId == row.ActorUserId && x.EntityId == row.Id && x.EntityType == "PentaTaskEnrollmentDraft" && x.Action == EnrollmentTaskExecutionAudit, token);
    private async Task<PentaConversationOutcome> StoreEnrollmentTask(PentaOnboardingDraft row, EnrollmentTaskBody body,
        Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = EnrollmentTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected enrollment operation bound exceeded.");
        var student = await db.Students.AsNoTracking().Where(x => x.AcademyId == row.AcademyId && x.Id == body.Admission.StudentId)
            .Select(x => new { x.FirstName, x.LastName }).SingleAsync(token);
        var batch = await db.Batches.AsNoTracking().Where(x => x.AcademyId == row.AcademyId && x.Id == body.Admission.BatchId).Select(x => x.Name).SingleAsync(token);
        db.AuditLogs.Add(new AuditLog { Id = action == EnrollmentTaskExecutionAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskEnrollmentDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskEnrollmentView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision, row.Revision,
            row.Status[EnrollmentTaskPrefix.Length..], body.PayloadHash, row.ExpiresAtUtc, body.Admission,
            new((student.FirstName + " " + student.LastName).Trim(), batch), body.ApprovalId, body.Receipt));
    }
    private static PentaConversationOutcome EnrollmentTaskChanged() => new(409, Error: "The enrollment request changed or could not be verified. Read the same operation before retrying.");
}
