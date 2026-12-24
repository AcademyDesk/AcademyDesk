using System.Data;
using System.Security.Claims;
using AcademyDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTaskReferenceChoice(Guid Id, string Label);
public sealed record PentaTaskReferences(string Entity, IReadOnlyList<PentaTaskReferenceChoice> Options, bool HasMore);

public sealed partial class PentaTaskConversations
{
    internal async Task<PentaConversationOutcome> ReferencesAsync(ClaimsPrincipal principal, Guid academy, string entity, string? query, CancellationToken token)
    {
        if (!access.ResultCoordinationEnabled) return new(404);
        if (!db.Database.IsSqlServer()) return new(503);
        if (entity is not ("course" or "branch" or "teacher" or "enrollment" or "batch" or "class-batch" or "class-session" or "invoice") || query?.Length > 80 || query?.Any(char.IsControl) == true) return new(400);
        if (entity is "enrollment" or "batch" && !access.EnrollmentLifecycleEnabled) return new(404);
        if (entity is "enrollment" or "batch" && (query?.Trim().Length ?? 0) < 2) return new(400);
        if (entity == "class-batch" && !access.ClassSessionsEnabled || entity == "class-session" && !access.ClassReschedulingEnabled) return new(404);
        if (entity is "class-batch" or "class-session" && (query?.Trim().Length ?? 0) < 2) return new(400);
        if (entity == "invoice" && !access.PaymentCollectionEnabled) return new(404);
        if (entity == "invoice" && (query?.Trim().Length ?? 0) < 2) return new(400);
        var connection = AcademyIdentityTransaction.Validate(db, identity);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using var linked = await AcademyIdentityTransaction.EnlistAsync(db, identity, tx, connection, token);
        await Lock(academy, token);
        var authority = await access.ResolveAsync(principal, academy, token);
        var tool = entity switch { "invoice" => PentaPaymentFields.Tool, "class-batch" => PentaTaskCatalog.ClassCreate, "class-session" => PentaTaskCatalog.ClassReschedule, "course" => PentaTaskCatalog.BatchCreate, "branch" => PentaOnboardingFields.Tool, "enrollment" => PentaEnrollmentFields.UpdateTool, "batch" => PentaEnrollmentFields.TransferTool, _ => PentaTeacherCreationFields.Tool };
        if (authority is null || !authority.Tools.Contains(tool) || entity == "invoice" && !await financePolicy.AllowsAsync(principal, academy, token)) return new(403);
        var term = query?.Trim() ?? "";
        var rows = entity switch {
            "invoice" => await (from invoice in db.Invoices.AsNoTracking()
                join student in db.Students.AsNoTracking() on invoice.StudentId equals student.Id
                where invoice.AcademyId == academy && student.AcademyId == academy && invoice.Status != "Cancelled" &&
                    (invoice.InvoiceNumber.Contains(term) || student.FirstName.Contains(term) || student.LastName.Contains(term))
                orderby invoice.InvoiceNumber, invoice.Id
                select new PentaTaskReferenceChoice(invoice.Id, invoice.InvoiceNumber + " · " + student.FirstName + " " + student.LastName + " · " + invoice.Currency)).Take(21).ToArrayAsync(token),
            "class-batch" => await db.Batches.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            "class-session" => await ClassTaskReferenceChoices(academy, term, token),
            "enrollment" => await (from enrollment in db.Enrollments.AsNoTracking()
                join student in db.Students.AsNoTracking() on enrollment.StudentId equals student.Id
                join batch in db.Batches.AsNoTracking() on enrollment.BatchId equals batch.Id
                where enrollment.AcademyId == academy && student.AcademyId == academy && batch.AcademyId == academy &&
                    (student.FirstName.Contains(term) || student.LastName.Contains(term) || batch.Name.Contains(term))
                orderby student.FirstName, student.LastName, batch.Name, enrollment.Id
                select new PentaTaskReferenceChoice(enrollment.Id, student.FirstName + " " + student.LastName + " · " + batch.Name + " · " + enrollment.Status)).Take(21).ToArrayAsync(token),
            "batch" => await db.Batches.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.EnrollmentStatus == "Open" && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            "course" => await db.Courses.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            "branch" => await db.Branches.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && x.Name.Contains(term))
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.Name)).ToArrayAsync(token),
            _ => await db.Teachers.AsNoTracking().Where(x => x.AcademyId == academy && x.IsActive && (x.FirstName + " " + x.LastName).Contains(term))
                .OrderBy(x => x.FirstName).ThenBy(x => x.Id).Take(21).Select(x => new PentaTaskReferenceChoice(x.Id, x.FirstName + " " + x.LastName)).ToArrayAsync(token) };
        Audit(academy, authority.ActorId, Guid.Empty, Guid.Empty, "ReferencesRead");
        await db.SaveChangesAsync(token); await tx.CommitAsync(token);
        return new(200, new PentaTaskReferences(entity, rows.Take(20).ToArray(), rows.Length > 20));
    }
    private async Task<PentaTaskReferenceChoice[]> ClassTaskReferenceChoices(Guid academy, string term, CancellationToken token)
    {
        var rows = await (from session in db.ClassSessions.AsNoTracking()
            join batch in db.Batches.AsNoTracking() on session.BatchId equals batch.Id
            where session.AcademyId == academy && batch.AcademyId == academy && session.Status == "Scheduled" &&
                session.StartUtc > Now && batch.Name.Contains(term)
            orderby session.StartUtc, session.Id
            select new { session.Id, batch.Name, session.StartUtc, session.EndUtc, session.DeliveryMode }).Take(21).ToArrayAsync(token);
        return rows.Select(x => new PentaTaskReferenceChoice(x.Id,
            FormattableString.Invariant($"{x.Name} · {x.StartUtc:yyyy-MM-dd HH:mm}–{x.EndUtc:HH:mm} UTC · {x.DeliveryMode}"))).ToArray();
    }
}
