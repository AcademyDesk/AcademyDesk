using AcademyDesk.Api.Intelligence.Penta;
using Xunit;

namespace AcademyDesk.Api.Tests;

public sealed class PentaQueryRoleBindingTests
{
    private static PentaQueryPlan Plan(string entity, Dictionary<string,string> filters) =>
        new(PentaQueryContract.Version, "search", entity, filters, null);

    [Theory]
    [InlineData("Restrict that timetable to Arjun's lessons.")]
    [InlineData("Only Morgan's classes")]
    [InlineData("Use instructor Morgan for those classes")]
    public void One_person_cannot_be_newly_bound_to_teacher_and_batch(string text) {
        var name = text.Contains("Arjun") ? "Arjun" : "Morgan";
        Assert.False(PentaQueryIntentGuard.Compatible(text, Plan("session", new() { ["name"]=name, ["teacher"]=name })));
    }

    [Fact]
    public void Explicit_equal_label_roles_and_existing_batch_remain_valid() {
        var plan=Plan("session",new() { ["name"]="Morgan", ["teacher"]="Morgan" });
        Assert.True(PentaQueryIntentGuard.Compatible("Show classes for batch Morgan taught by teacher Morgan",plan));
        var context=new PentaQueryContext("session", new() { ["name"]="Morgan", ["from"]="2026-12-01", ["through"]="2026-12-07" },[]);
        Assert.True(PentaQueryIntentGuard.Compatible("Only Morgan's classes",plan,context));
        Assert.False(PentaQueryIntentGuard.Compatible("Only Morgan's classes",plan,context with { Entity="batch" }));
    }

    [Fact]
    public void Student_attendance_cannot_duplicate_a_new_person_into_other_roles() {
        var plan=Plan("attendance",new() { ["name"]="Morgan", ["batch"]="Morgan", ["teacher"]="Morgan" });
        Assert.False(PentaQueryIntentGuard.Compatible("Morgan's class attendance",plan));
        Assert.True(PentaQueryIntentGuard.Compatible("Student Morgan's attendance for batch Morgan with teacher Morgan",plan));
    }
}
