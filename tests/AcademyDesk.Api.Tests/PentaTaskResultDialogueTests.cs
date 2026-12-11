using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;

namespace AcademyDesk.Api.Tests;

public sealed class PentaTaskResultDialogueTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);
    private static readonly PentaOperationalScope Scope = new("academy", "actor", "academydesk", "conversation", 1, 1);
    private static readonly IReadOnlySet<string> Keys = new HashSet<string> { PentaTaskCatalog.BatchCreate, PentaEnrollmentFields.CreateTool };
    private static readonly Guid Batch = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static object Field(string kind, object value) => new { kind, value };
    private static PentaTaskPlan Plan() => PentaTaskPlanning.Create(Scope, JsonSerializer.Serialize(new {
        contract = PentaTaskPlanning.Contract, base_revision = 0, steps = new object[] {
            new { id = "batch", tool_key = PentaTaskCatalog.BatchCreate, tool_revision = 1,
                fields = new { Name = Field("text", "Synthetic group"), CourseId = Field("reference", "22222222-2222-4222-8222-222222222222"), Capacity = Field("integer", 8) },
                bindings = new { }, depends_on = Array.Empty<string>() },
            new { id = "enroll", tool_key = PentaEnrollmentFields.CreateTool, tool_revision = 1,
                fields = new { StudentId = Field("reference", "33333333-3333-4333-8333-333333333333") },
                bindings = new { BatchId = new { step_id = "batch", output = "BatchId" } }, depends_on = Array.Empty<string>() }
        } }), Keys, Today);
    private static PentaTaskHostResult Result() => new(Scope, "batch", PentaTaskCatalog.BatchCreate, 1, "receipt-batch",
        new Dictionary<string, Guid> { ["BatchId"] = Batch });
    private static PentaTaskDecision Decide(PentaTaskPlan plan, string kind, object[]? edits = null) {
        var request = Guid.NewGuid();
        return PentaTaskDialogue.Apply(Scope, request, JsonSerializer.SerializeToElement(new {
            contract = PentaTaskDialogue.Contract, request_ref = request.ToString("D"), kind, plan = (object?)null, edits = edits ?? [] }),
            plan, Keys, Today, [Result()]);
    }

    [Fact]
    public void Verified_results_mark_saved_work_and_unlock_dependency_materialization_without_enabling_execution()
    {
        var plan = Plan(); var view = PentaTaskDialogue.View(plan, [Result()]);
        Assert.Equal("succeeded", view[0].GetProperty("status").GetString());
        Assert.Equal("ready-for-host-validation", view[1].GetProperty("status").GetString());
        Assert.All(view.EnumerateArray(), row => Assert.False(row.GetProperty("execution_enabled").GetBoolean()));
        using var payload = JsonDocument.Parse(PentaTaskPlanning.PreparePayload(plan, "enroll", [Result()], Keys, Today));
        Assert.Equal(Batch.ToString("D"), payload.RootElement.GetProperty("fields").GetProperty("BatchId").GetProperty("value").GetString());
    }
    [Fact]
    public void Status_is_truthful_about_saved_work_and_remaining_approval()
    {
        var decision = Decide(Plan(), "status"); Assert.Equal("STATUS", decision.Kind);
        Assert.Contains("1 of 2", decision.Message); Assert.Contains("verified saved", decision.Message);
        Assert.Contains("approval", decision.Message); Assert.DoesNotContain("Nothing has been executed", decision.Message);
    }
    [Fact]
    public void Completed_step_cannot_be_rewritten_by_a_later_model_edit()
    {
        Assert.Throws<ArgumentException>(() => Decide(Plan(), "edit", [new { step_id = "batch",
            set = new { Name = Field("text", "Unapproved replacement") }, remove = Array.Empty<string>() }]));
    }
    [Fact]
    public void Unfinished_step_edit_keeps_committed_identity_and_other_step_revision()
    {
        var decision = Decide(Plan(), "edit", [new { step_id = "enroll", set = new { Status = Field("text", "Active") }, remove = Array.Empty<string>() }]);
        Assert.Equal("DRAFT", decision.Kind); Assert.Equal(1, decision.Plan!.Steps.Single(x => x.Id == "batch").Revision);
        using var payload = JsonDocument.Parse(PentaTaskPlanning.PreparePayload(decision.Plan, "enroll", [Result()], Keys, Today));
        Assert.Equal(Batch.ToString("D"), payload.RootElement.GetProperty("fields").GetProperty("BatchId").GetProperty("value").GetString());
    }
    [Fact]
    public void Plan_cancellation_does_not_erase_committed_history_or_claim_no_changes()
    {
        var plan = Plan(); var decision = Decide(plan, "cancel"); Assert.Equal("UNSUPPORTED", decision.Kind);
        Assert.Same(plan, decision.Plan); Assert.Contains("Completed work is saved", decision.Message);
    }
}
