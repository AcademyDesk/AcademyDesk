using AcademyDesk.Api.Data;
using AcademyDesk.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AcademyDesk.Api.Tests;

public sealed class InvoiceReferenceCollisionTests
{
    [Fact]
    public async Task Burst_issuance_at_one_timestamp_has_unique_bounded_references_and_exact_readback()
    {
        using var db=new AcademyDeskDbContext(new DbContextOptionsBuilder<AcademyDeskDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var academy=Guid.NewGuid();var student=Guid.NewGuid();
        var now=new DateTime(2026,12,5,10,30,0,DateTimeKind.Utc);
        var plan=new InvoiceIssuancePlan(student,"Synthetic learner",null,true,null,null,null,1000m,
            1000m,"INR",DateOnly.FromDateTime(now),DateOnly.FromDateTime(now.AddDays(7)));
        var rows=Enumerable.Range(0,1000).Select(_=>InvoiceIssuance.Create(db,academy,plan,now)).ToArray();
        Assert.Equal(rows.Length,rows.Select(x=>x.InvoiceNumber).Distinct(StringComparer.Ordinal).Count());
        Assert.All(rows,row=>Assert.InRange(row.InvoiceNumber.Length,1,40));
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var first=await db.Invoices.SingleAsync(x=>x.Id==rows[0].Id);
        Assert.Equal(rows[0].InvoiceNumber,first.InvoiceNumber);Assert.Equal(1000m,first.TotalAmount);Assert.Equal("INR",first.Currency);
    }
}
