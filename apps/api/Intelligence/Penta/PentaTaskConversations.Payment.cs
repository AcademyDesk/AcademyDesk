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
public sealed record PentaTaskPaymentPreparation([property: JsonRequired] long ExpectedVersion,
    [property: JsonRequired] string StepId, long? PlanRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PentaTaskPaymentDecision([property: JsonRequired] long Revision,
    [property: JsonRequired] string PayloadHash, Guid? ApprovalId = null, string? Intent = null);
public sealed record PentaTaskPaymentLabels(string Student);
public sealed record PentaTaskPaymentPlan(Guid InvoiceId, string InvoiceNumber, string Currency,
    string AmountExact, string BalanceBeforeExact, string BalanceAfterExact, string Method);
public sealed record PentaTaskPaymentReceipt(Guid ReceiptId, Guid AuditId, Guid PaymentId, Guid InvoiceId,
    string AmountExact, string Currency, string RemainingBalanceExact, string Method, DateTime CompletedAtUtc);
public sealed record PentaTaskPaymentView(Guid RequestId, string StepId, long ContextVersion, long PlanRevision,
    long StepRevision, long Revision, string Status, string PayloadHash, DateTime ExpiresAtUtc,
    string Tool, PentaTaskPaymentPlan Plan, PentaTaskPaymentLabels Labels, Guid? ApprovalId, PentaTaskPaymentReceipt? Receipt);

public sealed partial class PentaTaskConversations
{
    internal enum PaymentTaskAction { Prepare, Read, Approve, Execute, Cancel }
    private const string PaymentTaskPurpose = "academy.task-payment.v1";
    private const string PaymentTaskPrefix = "TaskPayment";
    private const string PaymentTaskAudit = "PentaTaskPaymentRecorded";
    private sealed record PaymentTaskBody(string StepId, long PlanRevision, long StepRevision, long AuthorityVersion,
        string SourceHash, string PayloadHash, string Tool, PaymentCollectionPlan Plan,
        PaymentTaskSource Source, PentaTaskPaymentLabels Labels,
        Guid? ApprovalId = null, PentaTaskPaymentReceipt? Receipt = null);
    private sealed record PaymentTaskSource(Guid StudentId, Guid? FeePlanId, DateOnly IssuedDate, DateOnly DueDate, DateTime? UpdatedAtUtc);
    private sealed record PaymentTaskAssessment(int Status, PaymentCollectionPlan? Plan = null,
        PaymentTaskSource? Source = null, PentaTaskPaymentLabels? Labels = null, string? Error = null);

    internal async Task<PentaConversationOutcome> PaymentTaskAsync(PaymentTaskAction action, string tool,
        ClaimsPrincipal principal, Guid academy, Guid conversation, Guid request, PentaTaskPaymentPreparation? preparation,
        PentaTaskPaymentDecision? decision, CancellationToken token)
    {
        if (!access.PaymentCollectionEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (tool != PentaPaymentFields.Tool || conversation == Guid.Empty || request == Guid.Empty ||
            action == PaymentTaskAction.Prepare && (preparation is null || preparation.ExpectedVersion < 1 || preparation.PlanRevision is < 1 ||
                string.IsNullOrWhiteSpace(preparation.StepId) || preparation.StepId.Length > 64) ||
            action is PaymentTaskAction.Approve or PaymentTaskAction.Execute or PaymentTaskAction.Cancel &&
                (decision is null || decision.Revision < 1 || decision.PayloadHash is not { Length: 64 })) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token); // Lock order matches existing finance operations; invoice lock follows below.
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null || !authority.Tools.Contains(tool) || !await financePolicy.AllowsAsync(principal, academy, token)) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return PaymentTaskChanged();
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var committed = await VerifiedTaskResults(session, plan, authority, token);
        var id = new Guid(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
            PaymentTaskPurpose, academy, authority.ActorId, conversation, request, tool })).AsSpan(0, 16));
        var row = await db.PentaOnboardingDrafts.SingleOrDefaultAsync(x => x.Id == id && x.AcademyId == academy &&
            x.ActorUserId == authority.ActorId && x.SessionId == conversation, token);
        if (row is null)
        {
            if (action != PaymentTaskAction.Prepare) return new(404);
            if (preparation!.ExpectedVersion != session.Version || preparation.PlanRevision.HasValue && preparation.PlanRevision != plan.Revision ||
                committed.Any(x => x.StepId == preparation.StepId) || await HasBoundTaskOperation(session, token)) return PaymentTaskChanged();
            var step = plan.Steps.SingleOrDefault(x => x.Id == preparation.StepId);
            if (step?.ToolKey != tool) return PaymentTaskChanged();
            var assessed = await AssessPaymentTask(academy, tool, BatchPayload(plan, step.Id, authority.Tools, committed), token);
            if (assessed.Plan is not { } details) return new(assessed.Status, Error: assessed.Error);
            if (await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.CreatedAtUtc >= Now.Date, token) >= 100 ||
                await db.PentaOnboardingDrafts.CountAsync(x => x.AcademyId == academy && x.ActorUserId == authority.ActorId && x.CreatedAtUtc >= Now.Date, token) >= 20) return new(429);
            var source = TaskSourceHash(plan, step, authority.Tools, committed) ?? throw new InvalidOperationException("Payment source unavailable.");
            var expiry = session.ExpiresAtUtc < Now.AddMinutes(10) ? session.ExpiresAtUtc : Now.AddMinutes(10);
            row = new PentaOnboardingDraft { Id = id, AcademyId = academy, ActorUserId = authority.ActorId, SessionId = conversation,
                ContextVersion = session.Version, Revision = 1, Status = PaymentTaskPrefix + "Prepared", ProtectedBody = "", ExpiresAtUtc = expiry, CreatedAtUtc = Now };
            var body = new PaymentTaskBody(step.Id, plan.Revision, step.Revision, authority.Version, source, "", tool,
                details, assessed.Source!, assessed.Labels!);
            body = body with { PayloadHash = PaymentTaskDigest(body) };
            db.PentaOnboardingDrafts.Add(row);
            var prepared = await StorePaymentTask(row, body, request, "PentaTaskPaymentCollectionPrepared", 201, token);
            if (row.ExpiresAtUtc <= Now) return new(410);
            await transaction.CommitAsync(token); return prepared;
        }
        var stored = OpenPaymentTask(row);
        if (stored is null || stored.Tool != tool) return PaymentTaskChanged();
        if (stored.AuthorityVersion != authority.Version) return new(403);
        if (row.ExpiresAtUtc <= Now && row.Status != PaymentTaskPrefix + "Succeeded") return new(410);
        var current = plan.Steps.SingleOrDefault(x => x.Id == stored.StepId);
        if (current?.ToolKey != tool || current.Revision != stored.StepRevision ||
            stored.SourceHash != TaskSourceHash(plan, current, authority.Tools, committed.Where(x => x.StepId != current.Id).ToArray())) return PaymentTaskChanged();
        if (preparation is not null && (preparation.ExpectedVersion != row.ContextVersion || preparation.PlanRevision.HasValue && preparation.PlanRevision != stored.PlanRevision || preparation.StepId != stored.StepId)) return PaymentTaskChanged();
        if (decision is not null && (decision.PayloadHash != stored.PayloadHash || decision.Revision != row.Revision &&
            !(action == PaymentTaskAction.Execute && row.Status == PaymentTaskPrefix + "Succeeded" && decision.Revision == row.Revision - 1))) return PaymentTaskChanged();
        if (action is PaymentTaskAction.Read or PaymentTaskAction.Prepare || action == PaymentTaskAction.Execute && row.Status == PaymentTaskPrefix + "Succeeded")
        {
            if (action == PaymentTaskAction.Execute && (decision!.Intent is not null || decision.ApprovalId != stored.ApprovalId) ||
                stored.Receipt is not null && !await PaymentTaskReceiptExists(row, stored, token)) return PaymentTaskChanged();
            var recovered = await StorePaymentTask(row, stored, request, "PentaTaskPaymentCollectionRecovered", 200, token);
            await transaction.CommitAsync(token); return recovered;
        }
        if (row.Status == PaymentTaskPrefix + "Cancelled") return PaymentTaskChanged();
        if (action == PaymentTaskAction.Cancel)
        {
            if (row.Status == PaymentTaskPrefix + "Succeeded" || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null) return PaymentTaskChanged();
            row.Status = PaymentTaskPrefix + "Cancelled"; row.Revision++;
        }
        else
        {
            if (action == PaymentTaskAction.Approve && (row.Status != PaymentTaskPrefix + "Prepared" || decision!.Intent != PentaPaymentCollectionWorkflow.ApprovalIntent || decision.ApprovalId is not null) ||
                action == PaymentTaskAction.Execute && (row.Status != PaymentTaskPrefix + "Authorized" || stored.ApprovalId is null || decision!.ApprovalId != stored.ApprovalId || decision.Intent is not null)) return PaymentTaskChanged();
            var checkedPlan = await AssessPaymentTask(academy, tool, BatchPayload(plan, current.Id, authority.Tools, committed), token);
            if (checkedPlan.Plan is null) return new(checkedPlan.Status, Error: checkedPlan.Error);
            if (checkedPlan.Plan != stored.Plan || checkedPlan.Source != stored.Source)
                return new(409, Error: "The invoice changed after review. Prepare a new payment request.");
            if (action == PaymentTaskAction.Approve)
            {
                row.Status = PaymentTaskPrefix + "Authorized"; row.Revision++; stored = stored with { ApprovalId = Guid.NewGuid() };
            }
            else
            {
                // Assessment holds the shared invoice lock in this same outer transaction.
                var invoice = db.Invoices.Local.Single(x => x.AcademyId == academy && x.Id == stored.Plan.InvoiceId);
                var payment = InvoicePaymentCollection.Record(db, invoice, checkedPlan.Plan);
                row.Status = PaymentTaskPrefix + "Succeeded"; row.Revision++;
                stored = stored with { Receipt = new(Guid.NewGuid(), Guid.NewGuid(), payment.Id, invoice.Id,
                    stored.Plan.AmountExact, stored.Plan.Currency, stored.Plan.BalanceAfterExact, payment.Method, payment.PaidAtUtc) };
            }
        }
        var audit = action switch { PaymentTaskAction.Approve => "PentaTaskPaymentCollectionApproved", PaymentTaskAction.Cancel => "PentaTaskPaymentCollectionCancelled", _ => PaymentTaskAudit };
        var result = await StorePaymentTask(row, stored, request, audit, action == PaymentTaskAction.Execute ? 201 : 200, token);
        if (row.ExpiresAtUtc <= Now || session.ExpiresAtUtc <= Now) return new(410);
        await transaction.CommitAsync(token); return result;
    }

    private async Task<PaymentTaskAssessment> AssessPaymentTask(Guid academy, string tool, string? payload, CancellationToken token)
    {
        if (tool != PentaPaymentFields.Tool || payload is null || PentaPaymentFields.Read(payload) is not { } input)
            return new(400, Error: "Select an invoice, the exact received amount and a supported payment method.");
        await using var write = await InvoiceWriteScope.OpenAsync(db, academy, input.InvoiceId, token);
        if (write.Invoice is not { } invoice) return new(404);
        var (plan, error) = await InvoicePaymentCollection.ReviewAsync(db, invoice, input, token);
        if (plan is null) return new(400, Error: error);
        if (plan.Currency.Length != 3 || !plan.Currency.All(c => c is >= 'A' and <= 'Z') ||
            plan.Total < 0 || plan.Adjustments < 0 || plan.Collected < 0 || plan.BalanceAfter < 0)
            return new(400, Error: "The invoice currency or balance could not be verified.");
        var student = await db.Students.AsNoTracking().Where(x => x.AcademyId == academy && x.Id == invoice.StudentId)
            .Select(x => x.FirstName + " " + x.LastName).SingleOrDefaultAsync(token);
        if (string.IsNullOrWhiteSpace(student)) return new(409, Error: "The invoice student could not be verified.");
        return new(200, plan, new(invoice.StudentId, invoice.FeePlanId, invoice.IssuedDate, invoice.DueDate, invoice.UpdatedAtUtc), new(student));
    }
    private static string PaymentTaskDigest(PaymentTaskBody body) => EnrollmentTaskHash(new {
        body.SourceHash, body.Tool, body.Plan, body.Source, body.Labels });
    private static PentaTaskPaymentPlan PaymentTaskWire(PaymentCollectionPlan plan) => new(plan.InvoiceId,
        plan.InvoiceNumber, plan.Currency, plan.AmountExact, plan.BalanceBeforeExact, plan.BalanceAfterExact, plan.Method);
    private IDataProtector PaymentTaskProtector(PentaOnboardingDraft row) => protection.CreateProtector(PaymentTaskPurpose,
        row.Id.ToString("D"), row.AcademyId.ToString("D"), row.ActorUserId.ToString("D"), row.SessionId.ToString("D"),
        FormattableString.Invariant($"{row.ContextVersion}:{row.Revision}:{row.Status}:{row.ExpiresAtUtc.Ticks}"));
    private PaymentTaskBody? OpenPaymentTask(PentaOnboardingDraft row)
    {
        try
        {
            var body = JsonSerializer.Deserialize<PaymentTaskBody>(PaymentTaskProtector(row).Unprotect(row.ProtectedBody));
            if (body is null || body.Tool != PentaPaymentFields.Tool || body.PayloadHash != PaymentTaskDigest(body)) return null;
            return row.Status switch {
                "TaskPaymentPrepared" when body is { ApprovalId: null, Receipt: null } => body,
                "TaskPaymentAuthorized" when body is { ApprovalId: not null, Receipt: null } => body,
                "TaskPaymentSucceeded" when body is { ApprovalId: not null, Receipt: not null } => body,
                "TaskPaymentCancelled" when body.Receipt is null => body, _ => null };
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return null; }
    }
    private async Task<bool> PaymentTaskReceiptExists(PentaOnboardingDraft row, PaymentTaskBody body, CancellationToken token) =>
        body.Receipt is { } receipt && receipt.PaymentId != Guid.Empty && receipt.InvoiceId == body.Plan.InvoiceId &&
        receipt.AmountExact == body.Plan.AmountExact && receipt.Currency == body.Plan.Currency &&
        receipt.RemainingBalanceExact == body.Plan.BalanceAfterExact && receipt.Method == body.Plan.Method &&
        await db.Payments.AsNoTracking().AnyAsync(x => x.Id == receipt.PaymentId && x.AcademyId == row.AcademyId &&
            x.InvoiceId == receipt.InvoiceId && x.Amount == body.Plan.Amount && x.Currency == receipt.Currency &&
            x.Method == receipt.Method && x.Reference == null && x.PaidAtUtc == receipt.CompletedAtUtc, token) &&
        await db.AuditLogs.AsNoTracking().AnyAsync(x => x.Id == receipt.AuditId && x.AcademyId == row.AcademyId && x.ActorUserId == row.ActorUserId &&
            x.EntityId == row.Id && x.EntityType == "PentaTaskPaymentDraft" && x.Action == PaymentTaskAudit, token);
    private async Task<PentaConversationOutcome> StorePaymentTask(PentaOnboardingDraft row, PaymentTaskBody body, Guid request, string action, int status, CancellationToken token)
    {
        row.ProtectedBody = PaymentTaskProtector(row).Protect(JsonSerializer.Serialize(body)); row.UpdatedAtUtc = Now;
        if (row.ProtectedBody.Length > 14500) throw new InvalidOperationException("Protected payment operation bound exceeded.");
        db.AuditLogs.Add(new AuditLog { Id = action == PaymentTaskAudit ? body.Receipt!.AuditId : Guid.NewGuid(), AcademyId = row.AcademyId,
            ActorUserId = row.ActorUserId, EntityType = "PentaTaskPaymentDraft", EntityId = row.Id, Action = action, OccurredAtUtc = Now });
        await db.SaveChangesAsync(token);
        return new(status, new PentaTaskPaymentView(request, body.StepId, row.ContextVersion, body.PlanRevision, body.StepRevision,
            row.Revision, row.Status[PaymentTaskPrefix.Length..], body.PayloadHash, TaskWireUtc(row.ExpiresAtUtc), body.Tool, PaymentTaskWire(body.Plan), body.Labels, body.ApprovalId, body.Receipt));
    }
    private static PentaConversationOutcome PaymentTaskChanged() => new(409, Error: "The payment request changed or could not be verified. Read the same operation before retrying.");
}
