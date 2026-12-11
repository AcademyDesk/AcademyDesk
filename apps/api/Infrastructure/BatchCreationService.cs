using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace AcademyDesk.Api.Infrastructure;

internal sealed record BatchCreationOutcome(int HttpStatus, Batch? Batch = null, string? Error = null);

/// <summary>Shared batch definition/business operation. Does not grant authority,
/// approve an AI draft, or provide a tool endpoint. Callers must enforce current
/// host permissions, approval and mandatory audit. SQL callers must own the
/// transaction and retain its save/audit/commit boundary.</summary>
internal sealed class BatchCreationService(AcademyDeskDbContext db)
{
    private static readonly JsonSerializerOptions MeetingTimeJsonOptions = new() { PropertyNameCaseInsensitive = true };

    internal async Task<BatchCreationOutcome> CreateAsync(Guid academyId, CreateBatchRequest request, CancellationToken token)
    {
        if (db.Database.IsRelational() && (!db.Database.IsSqlServer() || db.Database.CurrentTransaction is null))
            return new(503, Error: "Batch creation requires the supported host transaction.");
        await new ClassSessionSchedulingService(db).LockAsync(academyId, token);
        if (!await db.Academies.AnyAsync(x => x.Id == academyId, token)) return new(404);
        if (!await EnrollmentAdmissionBoundary.TryLockAsync(db, academyId, token))
            return new(503, Error: EnrollmentAdmissionBoundary.BusyMessage);
        var problem = await ValidateAsync(academyId, request, token);
        if (problem is not null) return new(400, Error: problem);
        var batch = new Batch { AcademyId = academyId, Name = request.Name.Trim() };
        Apply(batch, request); db.Batches.Add(batch); await db.SaveChangesAsync(token);
        return new(201, batch);
    }

    internal async Task<string?> ValidateAsync(Guid academyId, BatchRequest r, CancellationToken token, Guid? ignore = null)
    {
        if (string.IsNullOrWhiteSpace(r.Name) || r.Capacity is < 1 or > 1000 || r.WaitlistCapacity is < 0 or > 1000) return "Enter a batch name, capacity between 1 and 1000, and a valid waitlist capacity.";
        if (r.EndDate.HasValue && r.StartDate.HasValue && r.EndDate < r.StartDate) return "End date cannot be earlier than the start date.";
        if (!new[] { "InPerson", "Online", "Hybrid" }.Contains((r.DeliveryMode ?? "InPerson").Replace(" ", ""), StringComparer.OrdinalIgnoreCase)) return "Delivery mode must be InPerson, Online, or Hybrid.";
        var onlineMode = (r.DeliveryMode ?? "").Replace(" ", "");
        if ((onlineMode.Equals("Online", StringComparison.OrdinalIgnoreCase) || onlineMode.Equals("Hybrid", StringComparison.OrdinalIgnoreCase)) && string.IsNullOrWhiteSpace(r.MeetingLink)) return "A meeting link is required for online and hybrid classes.";
        if (!string.IsNullOrWhiteSpace(r.MeetingDaysJson))
        {
            try
            {
                var sessions = JsonSerializer.Deserialize<List<BatchMeetingTime?>>(r.MeetingDaysJson, MeetingTimeJsonOptions);
                var validDays = new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
                if (sessions is null || sessions.Count == 0 || sessions.Any(x => x is null || !validDays.Contains(x.Day, StringComparer.OrdinalIgnoreCase) || !TimeOnly.TryParse(x.StartTime, out _)))
                    return "Select a valid class time for every teaching day.";
            }
            catch (JsonException) { return "Class times could not be read. Please select the teaching days again."; }
        }
        if (!new[] { "Open", "Waitlist", "Closed" }.Contains((r.EnrollmentStatus ?? "Open").Trim(), StringComparer.OrdinalIgnoreCase)) return "Enrolment status must be Open, Waitlist, or Closed.";
        if (!await db.Courses.AnyAsync(x => x.Id == r.CourseId && x.AcademyId == academyId, token)) return "The selected course does not belong to this academy.";
        if (r.BranchId.HasValue && !await db.Branches.AnyAsync(x => x.Id == r.BranchId && x.AcademyId == academyId, token)) return "The selected branch does not belong to this academy.";
        if (r.TeacherId.HasValue && !await db.Teachers.AnyAsync(x => x.Id == r.TeacherId && x.AcademyId == academyId, token)) return "The selected teacher does not belong to this academy.";
        var code = Clean(r.BatchCode); if (code is not null && await db.Batches.AnyAsync(x => x.AcademyId == academyId && x.Id != ignore && x.BatchCode == code, token)) return "That batch code is already in use.";
        // The existing SQL unique index is (AcademyId, Name). Validate it while
        // holding the same academy lock instead of leaking a duplicate-key500.
        var name = r.Name.Trim();
        if (await db.Batches.AnyAsync(x => x.AcademyId == academyId && x.Id != ignore && x.Name == name, token))
            return "That batch name is already in use.";
        return null;
    }
    internal static void Apply(Batch x, BatchRequest r) { x.Name = r.Name.Trim(); x.BatchCode = Clean(r.BatchCode); x.CourseId = r.CourseId; x.TeacherId = r.TeacherId; x.BranchId = r.BranchId; x.Capacity = r.Capacity; x.WaitlistCapacity = r.WaitlistCapacity; x.ClassType = r.ClassType ?? "Group"; x.SessionMinutes = r.SessionMinutes ?? 60; x.SessionsPerWeek = r.SessionsPerWeek ?? 1; x.MeetingDaysJson = Clean(r.MeetingDaysJson); x.MeetingLink = Clean(r.MeetingLink); x.DeliveryMode = string.IsNullOrWhiteSpace(r.DeliveryMode) ? "InPerson" : r.DeliveryMode.Replace(" ", "").Trim(); x.MeetingPattern = Clean(r.MeetingPattern); x.RoomName = Clean(r.RoomName); x.EnrollmentStatus = string.IsNullOrWhiteSpace(r.EnrollmentStatus) ? "Open" : r.EnrollmentStatus.Trim(); x.AdminNotes = Clean(r.AdminNotes); x.StartDate = r.StartDate; x.EndDate = r.EndDate; }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
