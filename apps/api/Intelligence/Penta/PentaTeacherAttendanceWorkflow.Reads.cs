using System.Security.Claims;
using AcademyDesk.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTeacherClassRead(Guid Id, Guid BatchId, string BatchName, DateTime StartUtc,
    DateTime EndUtc, string DeliveryMode, string? RoomName);
public sealed record PentaTeacherLearnerRead(Guid Id, string Name, string? StudentNumber);
public sealed record PentaTeacherReadPage<T>(string Protocol, Guid AcademyId, Guid? SessionId, DateTime AsOfUtc,
    DateTime? ThroughUtc, T[] Rows, bool HasMore);

public sealed partial class PentaTeacherAttendanceWorkflow
{
    public const string ReadProtocol = "teacher-workspace-read.v1";
    private const int ReadWindowDays = 31;
    public bool ReadsEnabled => Enabled && configuration.GetValue<bool>("Penta:TeacherWorkspaceReadsEnabled");

    // Separate versioned projections preserve the existing strict attendance option contracts.
    // These are current host reads; the model cannot supply a teacher, tenant or clock.
    internal Task<TeacherAttendanceOutcome<PentaTeacherReadPage<PentaTeacherClassRead>>> UpcomingClassesAsync(
        ClaimsPrincipal user, CancellationToken token)
    {
        if (!ReadsEnabled) return Task.FromResult(new TeacherAttendanceOutcome<PentaTeacherReadPage<PentaTeacherClassRead>>(404));
        return attendance.InTeacherScopeAsync<PentaTeacherReadPage<PentaTeacherClassRead>>(user, async actor =>
        {
            var now = Now;
            var through = now.AddDays(ReadWindowDays);
            var rows = await (from session in db.ClassSessions.AsNoTracking()
                join batch in db.Batches.AsNoTracking() on session.BatchId equals batch.Id
                where session.AcademyId == actor.AcademyId && batch.AcademyId == actor.AcademyId &&
                    session.TeacherId == actor.TeacherId && session.Status == "Scheduled" &&
                    session.StartUtc >= now && session.StartUtc < through
                orderby session.StartUtc, session.Id
                select new PentaTeacherClassRead(session.Id, batch.Id, batch.Name, session.StartUtc, session.EndUtc,
                    session.DeliveryMode, session.DeliveryMode == "InPerson" || session.DeliveryMode == "Hybrid" ? session.RoomName : null))
                .Take(OptionLimit + 1).ToArrayAsync(token);
            await AuditOptionAsync(actor, actor.AcademyId, "Academy", "PentaTeacherUpcomingClassesRead", token);
            return new(200, new(ReadProtocol, actor.AcademyId, null, now, through,
                rows.Take(OptionLimit).Select(row => row with {
                    StartUtc = DateTime.SpecifyKind(row.StartUtc, DateTimeKind.Utc),
                    EndUtc = DateTime.SpecifyKind(row.EndUtc, DateTimeKind.Utc)
                }).ToArray(), rows.Length > OptionLimit));
        }, token);
    }

    internal Task<TeacherAttendanceOutcome<PentaTeacherReadPage<PentaTeacherLearnerRead>>> ClassRosterAsync(
        ClaimsPrincipal user, Guid sessionId, string? input, CancellationToken token)
    {
        if (!ReadsEnabled) return Task.FromResult(new TeacherAttendanceOutcome<PentaTeacherReadPage<PentaTeacherLearnerRead>>(404));
        if (sessionId == Guid.Empty) return Task.FromResult(new TeacherAttendanceOutcome<PentaTeacherReadPage<PentaTeacherLearnerRead>>(400));
        return attendance.InAssignedSessionAsync<PentaTeacherReadPage<PentaTeacherLearnerRead>>(user, sessionId, async (actor, session) =>
        {
            string? query = null;
            if (input is not null)
            {
                if (!NormalizeOptionQuery(input, out var normalized)) return new(400, Error: "Enter 2 to 80 characters of a learner name.");
                query = normalized;
            }
            // A corrupt cross-tenant batch reference must not authorize a roster either.
            if (!await db.Batches.AnyAsync(x => x.Id == session.BatchId && x.AcademyId == actor.AcademyId, token)) return new(403);
            var rows = await db.Students.AsNoTracking().Where(student => student.AcademyId == actor.AcademyId &&
                    (query == null || (student.FirstName + " " + student.LastName).Contains(query)) &&
                    db.Enrollments.Any(enrollment => enrollment.AcademyId == actor.AcademyId && enrollment.BatchId == session.BatchId &&
                        enrollment.StudentId == student.Id && enrollment.Status == "Active"))
                .OrderBy(student => student.LastName).ThenBy(student => student.FirstName).ThenBy(student => student.Id)
                .Select(student => new PentaTeacherLearnerRead(student.Id, student.FirstName + " " + student.LastName, student.StudentNumber))
                .Take(OptionLimit + 1).ToArrayAsync(token);
            var now = Now;
            await AuditOptionAsync(actor, session.Id, "ClassSession", "PentaTeacherClassRosterRead", token);
            return new(200, new(ReadProtocol, actor.AcademyId, session.Id, now, null, rows.Take(OptionLimit).ToArray(), rows.Length > OptionLimit));
        }, token);
    }
}
