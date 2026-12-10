using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;
using AcademyDesk.Api.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Controllers;

[ApiController]
[Route("api/academies/{academyId:guid}/batches")]
public sealed class BatchesController(AcademyDeskDbContext dbContext) : ControllerBase
{

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BatchSummary>>> List(Guid academyId, CancellationToken token)
    {
        var batches = await dbContext.Batches.AsNoTracking().Where(x => x.AcademyId == academyId).OrderBy(x => x.Name).ToListAsync(token);
        var counts = await dbContext.Enrollments.AsNoTracking().Where(x => x.AcademyId == academyId && x.Status == "Active").GroupBy(x => x.BatchId).Select(x => new { BatchId = x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.BatchId, x => x.Count, token);
        var rows = batches.Select(x => Summary(x, counts.GetValueOrDefault(x.Id))).ToArray();
        return Ok(rows);
    }

    [HttpPost]
    [AtomicAcademyMutation(IncludePlatformOwner = true)]
    public async Task<ActionResult<BatchSummary>> Create(Guid academyId, CreateBatchRequest request, CancellationToken token)
    {
        var result = await new BatchCreationService(dbContext).CreateAsync(academyId, request, token);
        if (result.HttpStatus == 404) return NotFound();
        if (result.HttpStatus == 400) return BadRequest(new { message = result.Error });
        if (result.HttpStatus != 201) return StatusCode(result.HttpStatus, new { message = result.Error });
        var batch = result.Batch!;
        return Created($"/api/academies/{academyId}/batches/{batch.Id}", Summary(batch, 0));
    }

    [HttpPut("{batchId:guid}")]
    [AtomicAcademyMutation]
    public async Task<ActionResult<BatchSummary>> Update(Guid academyId, Guid batchId, UpdateBatchRequest request, CancellationToken token)
    {
        await using var ownedTransaction = await EnrollmentAdmissionBoundary.BeginOwnedAsync(dbContext, token);
        var scheduling = new ClassSessionSchedulingService(dbContext);
        // Match the protected enrollment lock order: academy, then admission.
        await scheduling.LockAsync(academyId, token);
        if (!await EnrollmentAdmissionBoundary.TryLockAsync(dbContext, academyId, token))
            return StatusCode(503, new { message = EnrollmentAdmissionBoundary.BusyMessage });
        var batch = await dbContext.Batches.SingleOrDefaultAsync(x => x.AcademyId == academyId && x.Id == batchId, token); if (batch is null) return NotFound();
        var problem = await new BatchCreationService(dbContext).ValidateAsync(academyId, request, token, batchId); if (problem is not null) return BadRequest(new { message = problem });
        var active = await dbContext.Enrollments.CountAsync(x => x.AcademyId == academyId && x.BatchId == batchId && x.Status == "Active", token); if (request.Capacity < active) return BadRequest(new { message = $"Capacity cannot be lower than the {active} active enrolments." });
        if (!await scheduling.TryReassignBatchTeacherAsync(batch, request.TeacherId, token))
            return Conflict(new { message = "Teacher clash: this teacher is already scheduled during a class in this batch." });
        BatchCreationService.Apply(batch, request); batch.IsActive = request.IsActive;
        await dbContext.SaveChangesAsync(token);
        if (ownedTransaction is not null) await ownedTransaction.CommitAsync(token);
        return Ok(Summary(batch, active));
    }

    private static BatchSummary Summary(Batch x, int active) => new(x.Id, x.Name, x.BatchCode, x.CourseId, x.TeacherId, x.BranchId, x.Capacity, x.WaitlistCapacity, x.DeliveryMode, x.MeetingPattern, x.MeetingLink, x.RoomName, x.EnrollmentStatus, x.AdminNotes, x.StartDate, x.EndDate, x.IsActive, active, x.ClassType, x.SessionMinutes, x.SessionsPerWeek, x.MeetingDaysJson);
}

public abstract record BatchRequest(string Name, string? BatchCode, Guid CourseId, Guid? TeacherId, Guid? BranchId, int Capacity, int WaitlistCapacity, string? DeliveryMode, string? MeetingPattern, string? RoomName, string? EnrollmentStatus, string? AdminNotes, DateOnly? StartDate, DateOnly? EndDate, string? ClassType = null, int? SessionMinutes = null, int? SessionsPerWeek = null, string? MeetingDaysJson = null, string? MeetingLink = null);
public sealed record CreateBatchRequest(string Name, string? BatchCode, Guid CourseId, Guid? TeacherId, Guid? BranchId, int Capacity, int WaitlistCapacity, string? DeliveryMode, string? MeetingPattern, string? RoomName, string? EnrollmentStatus, string? AdminNotes, DateOnly? StartDate, DateOnly? EndDate, string? ClassType = null, int? SessionMinutes = null, int? SessionsPerWeek = null, string? MeetingDaysJson = null, string? MeetingLink = null) : BatchRequest(Name, BatchCode, CourseId, TeacherId, BranchId, Capacity, WaitlistCapacity, DeliveryMode, MeetingPattern, RoomName, EnrollmentStatus, AdminNotes, StartDate, EndDate, ClassType, SessionMinutes, SessionsPerWeek, MeetingDaysJson, MeetingLink);
public sealed record UpdateBatchRequest(string Name, string? BatchCode, Guid CourseId, Guid? TeacherId, Guid? BranchId, int Capacity, int WaitlistCapacity, string? DeliveryMode, string? MeetingPattern, string? RoomName, string? EnrollmentStatus, string? AdminNotes, DateOnly? StartDate, DateOnly? EndDate, bool IsActive) : BatchRequest(Name, BatchCode, CourseId, TeacherId, BranchId, Capacity, WaitlistCapacity, DeliveryMode, MeetingPattern, RoomName, EnrollmentStatus, AdminNotes, StartDate, EndDate);
public sealed record BatchMeetingTime(string Day, string StartTime);
public sealed record BatchSummary(Guid Id, string Name, string? BatchCode, Guid CourseId, Guid? TeacherId, Guid? BranchId, int Capacity, int WaitlistCapacity, string DeliveryMode, string? MeetingPattern, string? MeetingLink, string? RoomName, string EnrollmentStatus, string? AdminNotes, DateOnly? StartDate, DateOnly? EndDate, bool IsActive, int ActiveEnrolments, string ClassType = "Group", int SessionMinutes = 60, int SessionsPerWeek = 1, string? MeetingDaysJson = null);
