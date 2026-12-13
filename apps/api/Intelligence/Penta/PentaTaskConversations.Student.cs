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
public sealed record PentaTaskStudentPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskStudentDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaTaskStudentView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    JsonElement Fields, string StudentName, Guid? ApprovalId, PentaOnboardingReceipt? Receipt);

public sealed partial class PentaTaskConversations
{
    private const string StudentTaskPurpose = "academy.task-student-create.v1";
    private const string StudentTaskPrefix = "TaskStudent";
    private const string StudentTaskExecutionAudit = "PentaTaskStudentCreated";
    private enum StudentTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private sealed record StudentTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, string Payload, Guid? ApprovalId = null, PentaOnboardingReceipt? Receipt = null);

    internal Task<PentaConversationOutcome> PrepareStudentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskStudentPreparation? input, CancellationToken token) => StudentTaskAsync(StudentTaskAction.Prepare, user, academy, conversation, request, input, null, token);
    internal Task<PentaConversationOutcome> ReadStudentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        CancellationToken token) => StudentTaskAsync(StudentTaskAction.Read, user, academy, conversation, request, null, null, token);
    internal Task<PentaConversationOutcome> ApproveStudentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskStudentDecision? input, CancellationToken token) => StudentTaskAsync(StudentTaskAction.Approve, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> ExecuteStudentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskStudentDecision? input, CancellationToken token) => StudentTaskAsync(StudentTaskAction.Execute, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> CancelStudentAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskStudentDecision? input, CancellationToken token) => StudentTaskAsync(StudentTaskAction.Cancel, user, academy, conversation, request, null, input, token);

    private async Task<PentaConversationOutcome> StudentTaskAsync(StudentTaskAction action, ClaimsPrincipal principal, Guid academy,
        Guid conversation, Guid request, PentaTaskStudentPreparation? preparation, PentaTaskStudentDecision? decision, CancellationToken token)
    {
        if (!access.StudentCreationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (conversation == Guid.Empty || request == Guid.Empty || action == StudentTaskAction.Prepare &&
            (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
             string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is StudentTaskAction.Approve or StudentTaskAction.Execute or StudentTaskAction.Cancel &&
            (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(PentaOnboardingFields.Tool)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return StudentTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { StudentTaskPurpose, academy, authority.ActorId, conversation, request })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != StudentTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return StudentTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != PentaOnboardingFields.Tool) return StudentTaskChanged();
            var payload = BatchPayload(plan, step.Id, authority.Tools, committed);
            if (payload is null || !PentaOnboardingFields.Ready(payload, Today)) return new(400, Error: "Complete the required student and guardian details before review.");
            var normalized = PentaOnboardingFields.NormalizeForCore(payload, Today);
            var problem = await ValidateStudentTask(normalized, academy, token);
            if (problem is not null) return problem;
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = TaskSourceHash(plan, step, authority.Tools, committed)
                ?? throw new InvalidOperationException("The student source could not be verified.");
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = StudentTaskPrefix + "Prepared", ProtectedBody = "",
                ExpiresAtUtc = new[] { session.ExpiresAtUtc, Now.AddMinutes(10) }.Min(), CreatedAtUtc = Now };
            var body = new StudentTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source,
                PentaOperationalPayload.Digest(normalized), normalized);
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StoreStudentTask(row, body, request, "PentaTaskStudentPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenStudentTask(row);
        if (stored is null) return StudentTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != StudentTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != PentaOnboardingFields.Tool || current.Revision != stored.StepRevision ||
            stored.SourceHash != TaskSourceHash(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return StudentTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return StudentTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == StudentTaskAction.Execute && row.Status == StudentTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return StudentTaskChanged();
        if (action is StudentTaskAction.Read or StudentTaskAction.Prepare)
        {
            if (stored.Receipt is not null && !await StudentTaskReceiptExists(row, stored, token)) return StudentTaskChanged();
            var recovered = await StoreStudentTask(row, stored, request, "PentaTaskStudentRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == StudentTaskPrefix + "Cancelled") return StudentTaskChanged();
        if (action == StudentTaskAction.Execute && row.Status == StudentTaskPrefix + "Succeeded")
        {
            if (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId || !await StudentTaskReceiptExists(row, stored, token)) return StudentTaskChanged();
            var recovered = await StoreStudentTask(row, stored, request, "PentaTaskStudentRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (action == StudentTaskAction.Cancel)
        {
            if (row.Status == StudentTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return StudentTaskChanged();
            row.Status = StudentTaskPrefix + "Cancelled"; row.Revision++;
        }
        else if (action == StudentTaskAction.Approve)
        {
            if (row.Status != StudentTaskPrefix + "Prepared" || decision!.Intent != PentaOnboardingDraftService.CreationIntent || decision.ApprovalId is not null) return StudentTaskChanged();
            var problem = await ValidateStudentTask(stored.Payload, academy, token);
            if (problem is not null) return problem;
            row.Status = StudentTaskPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
        }
        else
        {
            if (row.Status != StudentTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return StudentTaskChanged();
            var problem = await ValidateStudentTask(stored.Payload, academy, token);
            if (problem is not null) return problem;
            if (!PentaOnboardingFields.TryRead(stored.Payload, out var requestFields)) return StudentTaskChanged();
            var created = await onboarding.CreateAsync(principal, academy, requestFields!, token);
            if (created.HttpStatus != 200 || created.Result is null) return new(created.HttpStatus, Error: created.Error);
            if (created.Result.StudentAccountCreated || created.Result.ParentAccountCreated)
                throw new InvalidOperationException("Conversational intake cannot create login accounts.");
            row.Status = StudentTaskPrefix + "Succeeded"; row.Revision++;
            stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), created.Result.Id, created.Result.ParentId, Now) };
        }
        var audit = action switch { StudentTaskAction.Approve => "PentaTaskStudentApproved", StudentTaskAction.Cancel => "PentaTaskStudentCancelled", _ => StudentTaskExecutionAudit };
        var saved = await StoreStudentTask(row, stored, request, audit, action == StudentTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return saved;
    }

    private async Task<PentaConversationOutcome?> ValidateStudentTask(string payload, Guid academy, CancellationToken token)
    {
        if (!PentaOnboardingFields.TryRead(payload, out var request)) return new(400);
        if (await StudentOnboardingRules.ValidateAsync(db, academy, request!, Today, token) is { } problem) return new(400, Error: problem);
        var first = request!.StudentFirstName.Trim().ToUpperInvariant(); var last = request.StudentLastName.Trim().ToUpperInvariant();
        if (await db.Students.AsNoTracking().AnyAsync(x => x.AcademyId == academy && x.DateOfBirth == request.DateOfBirth &&
            x.FirstName.Trim().ToUpper() == first && x.LastName.Trim().ToUpper() == last, token))
            return new(409, Error: "A possible matching student exists. Review existing records before creating another.");
        return null;
    }
    private IDataProtector StudentTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(StudentTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private StudentTaskBody? OpenStudentTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<StudentTaskBody>(StudentTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || !PentaOperationalPayload.MatchesDigest(body.Payload, body.PayloadHash) || !PentaOnboardingFields.TryRead(body.Payload, out _)) return null;
            return row.Status switch {
                "TaskStudentPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskStudentAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskStudentSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskStudentCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> StudentTaskReceiptExists(PentaOnboardingDraft row, StudentTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && await db.Students.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.Id == receipt.StudentId, token) &&
        (receipt.GuardianId == null || await db.Guardians.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.Id == receipt.GuardianId, token) &&
            await db.StudentGuardians.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.StudentId == receipt.StudentId && x.GuardianId == receipt.GuardianId, token)) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId &&
            x.ActorUserId == row.ActorUserId && x.EntityId == row.Id && x.EntityType == "PentaTaskStudentDraft" && x.Action == StudentTaskExecutionAudit, token);
    private async Task<PentaConversationOutcome> StoreStudentTask(PentaOnboardingDraft row, StudentTaskBody body,
        Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = StudentTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected student operation bound exceeded.");
        if (!PentaOnboardingFields.TryRead(body.Payload, out var details)) throw new InvalidOperationException("Student review changed.");
        using var payload = JsonDocument.Parse(body.Payload);
        db.AuditLogs.Add(new AuditLog { Id = action == StudentTaskExecutionAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskStudentDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskStudentView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision, row.Revision,
            row.Status[StudentTaskPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), payload.RootElement.GetProperty("fields").Clone(),
            (details!.StudentFirstName + " " + details.StudentLastName).Trim(), body.ApprovalId, body.Receipt));
    }
    private static PentaConversationOutcome StudentTaskChanged() => new(409, Error: "The student request changed or could not be verified. Read the same operation before retrying.");
}
