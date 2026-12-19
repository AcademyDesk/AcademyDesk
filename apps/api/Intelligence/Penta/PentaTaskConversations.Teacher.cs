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
public sealed record PentaTaskTeacherPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskTeacherDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaTaskTeacherView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    JsonElement Fields, string TeacherName, Guid? ApprovalId, PentaTeacherCreationReceipt? Receipt, string? BranchLabel);

public sealed partial class PentaTaskConversations
{
    private const string TeacherTaskPurpose = "academy.task-teacher-create.v1";
    private const string TeacherTaskPrefix = "TaskTeacher";
    private const string TeacherTaskExecutionAudit = "PentaTaskTeacherCreated";
    private enum TeacherTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private sealed record TeacherTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, string Payload, Guid? ApprovalId = null, PentaTeacherCreationReceipt? Receipt = null, string? BranchLabel = null);

    internal Task<PentaConversationOutcome> PrepareTeacherAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskTeacherPreparation? input, CancellationToken token) => TeacherTaskAsync(TeacherTaskAction.Prepare, user, academy, conversation, request, input, null, token);
    internal Task<PentaConversationOutcome> ReadTeacherAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        CancellationToken token) => TeacherTaskAsync(TeacherTaskAction.Read, user, academy, conversation, request, null, null, token);
    internal Task<PentaConversationOutcome> ApproveTeacherAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskTeacherDecision? input, CancellationToken token) => TeacherTaskAsync(TeacherTaskAction.Approve, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> ExecuteTeacherAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskTeacherDecision? input, CancellationToken token) => TeacherTaskAsync(TeacherTaskAction.Execute, user, academy, conversation, request, null, input, token);
    internal Task<PentaConversationOutcome> CancelTeacherAsync(ClaimsPrincipal user, Guid academy, Guid conversation, Guid request,
        PentaTaskTeacherDecision? input, CancellationToken token) => TeacherTaskAsync(TeacherTaskAction.Cancel, user, academy, conversation, request, null, input, token);

    private async Task<PentaConversationOutcome> TeacherTaskAsync(TeacherTaskAction action, ClaimsPrincipal principal, Guid academy,
        Guid conversation, Guid request, PentaTaskTeacherPreparation? preparation, PentaTaskTeacherDecision? decision, CancellationToken token)
    {
        if (!access.TeacherCreationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (conversation == Guid.Empty || request == Guid.Empty || action == TeacherTaskAction.Prepare &&
            (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
             string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is TeacherTaskAction.Approve or TeacherTaskAction.Execute or TeacherTaskAction.Cancel &&
            (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(PentaTeacherCreationFields.Tool)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return TeacherTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { TeacherTaskPurpose, academy, authority.ActorId, conversation, request })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != TeacherTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return TeacherTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != PentaTeacherCreationFields.Tool) return TeacherTaskChanged();
            var payload = BatchPayload(plan, step.Id, authority.Tools, committed);
            if (payload is null || !PentaTeacherCreationFields.HasRequiredFields(payload)) return new(400, Error: "Complete the teacher first and last name before review.");
            var normalized = PentaTeacherCreationFields.NormalizeForCore(payload);
            var problem = await ValidateTeacherTask(normalized, academy, token);
            if (problem is not null) return problem;
            PentaTeacherCreationFields.TryRead(normalized, out var canonical);
            var branch = canonical!.BranchId is { } branchId ? await db.Branches.AsNoTracking()
                .Where(x => x.AcademyId == academy && x.Id == branchId).Select(x => x.Name).SingleAsync(token) : null;
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = TaskSourceHash(plan, step, authority.Tools, committed)
                ?? throw new InvalidOperationException("The teacher source could not be verified.");
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = TeacherTaskPrefix + "Prepared", ProtectedBody = "",
                ExpiresAtUtc = new[] { session.ExpiresAtUtc, Now.AddMinutes(10) }.Min(), CreatedAtUtc = Now };
            var body = new TeacherTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source,
                PentaOperationalPayload.Digest(normalized), normalized, BranchLabel: branch);
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StoreTeacherTask(row, body, request, "PentaTaskTeacherPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenTeacherTask(row);
        if (stored is null) return TeacherTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != TeacherTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != PentaTeacherCreationFields.Tool || current.Revision != stored.StepRevision ||
            stored.SourceHash != TaskSourceHash(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return TeacherTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return TeacherTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == TeacherTaskAction.Execute && row.Status == TeacherTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return TeacherTaskChanged();
        if (action is TeacherTaskAction.Read or TeacherTaskAction.Prepare)
        {
            if (stored.Receipt is not null && !await TeacherTaskReceiptExists(row, stored, token)) return TeacherTaskChanged();
            var recovered = await StoreTeacherTask(row, stored, request, "PentaTaskTeacherRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == TeacherTaskPrefix + "Cancelled") return TeacherTaskChanged();
        if (action == TeacherTaskAction.Execute && row.Status == TeacherTaskPrefix + "Succeeded")
        {
            if (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId || !await TeacherTaskReceiptExists(row, stored, token)) return TeacherTaskChanged();
            var recovered = await StoreTeacherTask(row, stored, request, "PentaTaskTeacherRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (action == TeacherTaskAction.Cancel)
        {
            if (row.Status == TeacherTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return TeacherTaskChanged();
            row.Status = TeacherTaskPrefix + "Cancelled"; row.Revision++;
        }
        else if (action == TeacherTaskAction.Approve)
        {
            if (row.Status != TeacherTaskPrefix + "Prepared" || decision!.Intent != PentaTeacherCreationWorkflow.CreationIntent || decision.ApprovalId is not null) return TeacherTaskChanged();
            var problem = await ValidateTeacherTask(stored.Payload, academy, token);
            if (problem is not null) return problem;
            row.Status = TeacherTaskPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
        }
        else
        {
            if (row.Status != TeacherTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return TeacherTaskChanged();
            var problem = await ValidateTeacherTask(stored.Payload, academy, token);
            if (problem is not null) return problem;
            if (!PentaTeacherCreationFields.TryRead(stored.Payload, out var requestFields)) return TeacherTaskChanged();
            var created = await teacherCreation.CreateAsync(principal, academy, requestFields!, token);
            if (created.HttpStatus != 201 || created.Result is null) return new(created.HttpStatus, Error: created.Error);
            row.Status = TeacherTaskPrefix + "Succeeded"; row.Revision++;
            stored = stored with { Receipt = new(Guid.NewGuid(), created.Result.Id, Guid.NewGuid(), Now) };
        }
        var audit = action switch { TeacherTaskAction.Approve => "PentaTaskTeacherApproved", TeacherTaskAction.Cancel => "PentaTaskTeacherCancelled", _ => TeacherTaskExecutionAudit };
        var saved = await StoreTeacherTask(row, stored, request, audit, action == TeacherTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return saved;
    }

    private async Task<PentaConversationOutcome?> ValidateTeacherTask(string payload, Guid academy, CancellationToken token)
    {
        var problem = await PentaTeacherConversationRules.ValidateAsync(db, academy, payload, token);
        return problem is { } value ? new(value.Status, Error: value.Error) : null;
    }
    private IDataProtector TeacherTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(TeacherTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private TeacherTaskBody? OpenTeacherTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<TeacherTaskBody>(TeacherTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || !PentaOperationalPayload.MatchesDigest(body.Payload, body.PayloadHash) || !PentaTeacherCreationFields.TryRead(body.Payload, out _)) return null;
            return row.Status switch {
                "TaskTeacherPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskTeacherAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskTeacherSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskTeacherCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> TeacherTaskReceiptExists(PentaOnboardingDraft row, TeacherTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && await db.Teachers.AsNoTracking().AnyAsync(x => x.AcademyId == row.AcademyId && x.Id == receipt.TeacherId, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId &&
            x.ActorUserId == row.ActorUserId && x.EntityId == row.Id && x.EntityType == "PentaTaskTeacherDraft" && x.Action == TeacherTaskExecutionAudit, token);
    private async Task<PentaConversationOutcome> StoreTeacherTask(PentaOnboardingDraft row, TeacherTaskBody body,
        Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = TeacherTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected teacher operation bound exceeded.");
        if (!PentaTeacherCreationFields.TryRead(body.Payload, out var details)) throw new InvalidOperationException("Teacher review changed.");
        using var payload = JsonDocument.Parse(body.Payload);
        db.AuditLogs.Add(new AuditLog { Id = action == TeacherTaskExecutionAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskTeacherDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskTeacherView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision, row.Revision,
            row.Status[TeacherTaskPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), payload.RootElement.GetProperty("fields").Clone(),
            (details!.FirstName + " " + details.LastName).Trim(), body.ApprovalId, body.Receipt, body.BranchLabel));
    }
    private static PentaConversationOutcome TeacherTaskChanged() => new(409, Error: "The teacher request changed or could not be verified. Read the same operation before retrying.");
}
