using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Data;
using AcademyDesk.Api.Domain.Entities;
using AcademyDesk.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Tests;

public sealed class BatchCreationServiceTests
{
    [Theory]
    [InlineData("online")]
    [InlineData("hYbRiD")]
    public async Task Accepted_case_insensitive_online_modes_still_require_a_meeting_link(string mode)
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=new Academy{Name="Synthetic"};var course=new ProgramCourse{AcademyId=academy.Id,Name="Synthetic"};db.AddRange(academy,course);await db.SaveChangesAsync();
        var result=await new BatchCreationService(db).CreateAsync(academy.Id,Request(course.Id) with{DeliveryMode=mode},default);
        Assert.Equal(400,result.HttpStatus);Assert.Equal("A meeting link is required for online and hybrid classes.",result.Error);Assert.Empty(await db.Batches.ToArrayAsync());
    }
    private static CreateBatchRequest Request(Guid course,string? code=null,Guid? teacher=null,Guid? branch=null) =>
        new("  Synthetic group  ",code,course,teacher,branch,12,0,null,null,null,null,null,null,null);

    [Fact]
    public async Task Shared_creation_keeps_optional_fields_and_defaults_without_inventing_references()
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=new Academy{Name="Synthetic"};var course=new ProgramCourse{AcademyId=academy.Id,Name="Mathematics"};db.AddRange(academy,course);await db.SaveChangesAsync();
        var result=await new BatchCreationService(db).CreateAsync(academy.Id,Request(course.Id),default);
        Assert.Equal(201,result.HttpStatus);var row=Assert.IsType<Batch>(result.Batch);Assert.Equal("Synthetic group",row.Name);Assert.Null(row.BatchCode);Assert.Null(row.TeacherId);Assert.Null(row.BranchId);Assert.Null(row.RoomName);Assert.Null(row.MeetingLink);Assert.Equal("InPerson",row.DeliveryMode);Assert.Equal(60,row.SessionMinutes);
        db.ChangeTracker.Clear();Assert.Equal(row.Id,(await db.Batches.SingleAsync()).Id);
    }

    [Theory]
    [InlineData("course")]
    [InlineData("teacher")]
    [InlineData("branch")]
    public async Task Shared_creation_rejects_foreign_references_without_a_row(string field)
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=new Academy{Name="Local"};var foreign=new Academy{Name="Foreign"};var course=new ProgramCourse{AcademyId=academy.Id,Name="Local"};var other=new ProgramCourse{AcademyId=foreign.Id,Name="Foreign"};var teacher=new Teacher{AcademyId=foreign.Id,FirstName="Synthetic",LastName="Foreign"};var branch=new Branch{AcademyId=foreign.Id,Name="Foreign"};db.AddRange(academy,foreign,course,other,teacher,branch);await db.SaveChangesAsync();
        var request=Request(field=="course"?other.Id:course.Id,teacher:field=="teacher"?teacher.Id:null,branch:field=="branch"?branch.Id:null);
        var result=await new BatchCreationService(db).CreateAsync(academy.Id,request,default);Assert.Equal(400,result.HttpStatus);Assert.Null(result.Batch);Assert.Empty(await db.Batches.ToArrayAsync());
    }

    [Fact]
    public async Task Existing_unique_name_rule_returns_domain_rejection_and_excludes_current_row_on_update()
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=new Academy{Name="Synthetic"};var course=new ProgramCourse{AcademyId=academy.Id,Name="Synthetic"};db.AddRange(academy,course);await db.SaveChangesAsync();
        var service=new BatchCreationService(db);var first=await service.CreateAsync(academy.Id,Request(course.Id,"NAME-1"),default);
        var next=await service.CreateAsync(academy.Id,Request(course.Id,"NAME-2"),default);
        Assert.Equal(400,next.HttpStatus);Assert.Equal("That batch name is already in use.",next.Error);
        Assert.Null(await service.ValidateAsync(academy.Id,Request(course.Id,"NAME-1"),default,first.Batch!.Id));
        Assert.Single(await db.Batches.ToArrayAsync());
    }

    [Fact]
    public async Task Manual_and_shared_creation_use_the_same_trimmed_duplicate_code_rule()
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=new Academy{Name="Synthetic"};var course=new ProgramCourse{AcademyId=academy.Id,Name="Synthetic"};db.AddRange(academy,course);await db.SaveChangesAsync();
        var first=await new BatchesController(db).Create(academy.Id,Request(course.Id," CODE-1 "),default);Assert.IsType<Microsoft.AspNetCore.Mvc.CreatedResult>(first.Result);
        var next=await new BatchCreationService(db).CreateAsync(academy.Id,Request(course.Id,"CODE-1"),default);Assert.Equal(400,next.HttpStatus);Assert.Equal("That batch code is already in use.",next.Error);Assert.Single(await db.Batches.ToArrayAsync());
    }
}
