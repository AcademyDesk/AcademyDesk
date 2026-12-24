using System.Data;
using System.Security.Claims;
using System.Text.Json;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTaskStepPreparation(string StepId, string ToolKey, long Version, long PlanRevision, long StepRevision,
    string Status, JsonElement Fields, string PayloadHash, IReadOnlyList<string> SourceReceipts, bool ExecutionEnabled = false);

public sealed partial class PentaTaskConversations
{
    // The encrypted, committed operation rows ARE the ledger. Never trust a model,
    // browser result claim or a second unaudited copy of produced record IDs.
    private async Task<IReadOnlyList<PentaTaskHostResult>> VerifiedTaskResults(PentaMiniSession session, PentaTaskPlan plan,
        PentaTaskAuthority authority, CancellationToken token)
    {
        var rows = await db.PentaOnboardingDrafts.AsNoTracking().Where(x => x.AcademyId == session.AcademyId &&
            x.ActorUserId == session.ActorUserId && x.SessionId == session.Id &&
            (x.Status == EnrollmentLifecycleTaskPrefix + "Succeeded" || x.Status == BatchPrefix + "Succeeded" || x.Status == EnrollmentTaskPrefix + "Succeeded" ||
             x.Status == StudentTaskPrefix + "Succeeded" || x.Status == TeacherTaskPrefix + "Succeeded" || x.Status == ClassTaskPrefix + "Succeeded" || x.Status == PaymentTaskPrefix + "Succeeded")).ToArrayAsync(token);
        var results = new List<PentaTaskHostResult>();
        var bodies = new List<BatchBody>();
        var enrollments = new List<EnrollmentTaskBody>();
        var students = new List<StudentTaskBody>();
        var teachers = new List<TeacherTaskBody>();
        var lifecycle = new List<EnrollmentLifecycleTaskBody>();
        foreach (var row in rows.Where(x => x.Status == TeacherTaskPrefix + "Succeeded"))
        {
            var body = OpenTeacherTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != PentaTeacherCreationFields.Tool ||
                body.AuthorityVersion != authority.Version || step.Revision != body.StepRevision ||
                results.Any(x => x.StepId == body.StepId) || !await TeacherTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed teacher result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["TeacherId"] = receipt.TeacherId }));
            teachers.Add(body);
        }
        foreach (var row in rows.Where(x => x.Status == StudentTaskPrefix + "Succeeded"))
        {
            var body = OpenStudentTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != PentaOnboardingFields.Tool ||
                body.AuthorityVersion != authority.Version || step.Revision != body.StepRevision ||
                results.Any(x => x.StepId == body.StepId) || !await StudentTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed student result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["StudentId"] = receipt.StudentId }));
            students.Add(body);
        }
        foreach (var row in rows.Where(x => x.Status == BatchPrefix + "Succeeded"))
        {
            var body = OpenBatch(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step is null || step.ToolKey != PentaTaskCatalog.BatchCreate ||
                body.AuthorityVersion != authority.Version || step.Revision != body.StepRevision ||
                results.Any(x => x.StepId == body.StepId) || !await BatchReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed task result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["BatchId"] = receipt.BatchId }));
            bodies.Add(body);
        }
        foreach (var row in rows.Where(x => x.Status == EnrollmentTaskPrefix + "Succeeded"))
        {
            var body = OpenEnrollmentTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != PentaEnrollmentFields.CreateTool ||
                body.AuthorityVersion != authority.Version || step.Revision != body.StepRevision ||
                results.Any(x => x.StepId == body.StepId) || !await EnrollmentTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed task result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["EnrollmentId"] = receipt.Enrollment.Id }));
            enrollments.Add(body);
        }
        foreach (var row in rows.Where(x => x.Status == EnrollmentLifecycleTaskPrefix + "Succeeded"))
        {
            var body = OpenEnrollmentLifecycleTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != body.Change.Tool ||
                body.AuthorityVersion != authority.Version || step.Revision != body.StepRevision ||
                results.Any(x => x.StepId == body.StepId) || !await EnrollmentLifecycleTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed enrollment lifecycle result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"), new Dictionary<string, Guid>()));
            lifecycle.Add(body);
        }
        foreach (var row in rows.Where(x => x.Status == PaymentTaskPrefix + "Succeeded"))
        {
            var body = OpenPaymentTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != PentaPaymentFields.Tool || body.AuthorityVersion != authority.Version ||
                step.Revision != body.StepRevision || results.Any(x => x.StepId == body.StepId) || !await PaymentTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed payment result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["PaymentId"] = receipt.PaymentId }));
        }
        foreach (var row in rows.Where(x => x.Status == PaymentTaskPrefix + "Succeeded"))
        {
            var body = OpenPaymentTask(row)!;
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed payment inputs could not be verified.");
        }
        foreach (var row in rows.Where(x => x.Status == ClassTaskPrefix + "Succeeded"))
        {
            var body = OpenClassTask(row);
            var step = body is null ? null : plan.Steps.SingleOrDefault(x => x.Id == body.StepId);
            if (body?.Receipt is not { } receipt || step?.ToolKey != body.Tool || body.AuthorityVersion != authority.Version ||
                step.Revision != body.StepRevision || results.Any(x => x.StepId == body.StepId) || !await ClassTaskReceiptExists(row, body, token))
                throw new InvalidOperationException("The committed class result could not be verified.");
            results.Add(new(plan.Scope, step.Id, step.ToolKey, step.Revision, receipt.ReceiptId.ToString("D"),
                new Dictionary<string, Guid> { ["SessionId"] = receipt.Session.Id }));
        }
        foreach (var row in rows.Where(x => x.Status == ClassTaskPrefix + "Succeeded"))
        {
            var body = OpenClassTask(row)!;
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed class inputs could not be verified.");
        }
        foreach (var body in lifecycle)
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed enrollment lifecycle inputs could not be verified.");
        foreach (var body in bodies)
            if (!PentaOperationalPayload.MatchesDigest(BatchPayload(plan, body.StepId, authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray())!, body.PayloadHash))
                throw new InvalidOperationException("The committed task inputs could not be verified.");
        foreach (var body in enrollments)
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed enrollment inputs could not be verified.");
        foreach (var body in students)
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed student inputs could not be verified.");
        foreach (var body in teachers)
            if (TaskSourceHash(plan, plan.Steps.Single(x => x.Id == body.StepId), authority.Tools,
                results.Where(x => x.StepId != body.StepId).ToArray()) != body.SourceHash)
                throw new InvalidOperationException("The committed teacher inputs could not be verified.");
        return results;
    }

    internal async Task<PentaConversationOutcome> StepPreparationAsync(ClaimsPrincipal principal, Guid academy, Guid conversation,
        string stepId, CancellationToken token)
    {
        if (!access.ResultCoordinationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (conversation == Guid.Empty || string.IsNullOrWhiteSpace(stepId) || stepId.Length > 64) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, transaction, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        if (authority is null) return new(403);
        var session = await Own(academy, authority.ActorId, conversation, token);
        if (session is null) return new(404);
        if (session.ExpiresAtUtc <= Now) return new(410);
        if (session.ProtectedOnboardingState != Marker || session.PendingRequestId is not null) return new(409);
        var state = ReadState(session);
        if (state.AuthorityVersion != authority.Version || state.Plan is not { } plan || plan.Scope != Scope(authority, conversation)) return new(403);
        var step = plan.Steps.SingleOrDefault(x => x.Id == stepId);
        if (step is null || !authority.Tools.Contains(step.ToolKey)) return new(404);
        var results = await VerifiedTaskResults(session, plan, authority, token);
        string payload;
        try { payload = PentaTaskPlanning.PreparePayload(plan, stepId, results, authority.Tools, Today); }
        catch (ArgumentException) { return new(409, Error: "This task is completed or still needs details or verified dependency results."); }
        using var parsed = JsonDocument.Parse(payload);
        var view = new PentaTaskStepPreparation(step.Id, step.ToolKey, session.Version, plan.Revision, step.Revision,
            "ready-for-host-validation", parsed.RootElement.GetProperty("fields").Clone(), PentaOperationalPayload.Digest(payload),
            results.Where(x => step.Dependencies.Contains(x.StepId)).Select(x => x.ReceiptRef).ToArray());
        Audit(academy, authority.ActorId, conversation, Guid.Empty, "StepPreparationRead");
        await db.SaveChangesAsync(token); await transaction.CommitAsync(token); return new(200, view);
    }
}
