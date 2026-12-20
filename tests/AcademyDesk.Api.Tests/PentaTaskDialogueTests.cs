using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;

namespace AcademyDesk.Api.Tests;

public sealed class PentaTaskDialogueTests
{
    private static readonly DateOnly Today = new(2026,11,23);
    private static readonly PentaOperationalScope Scope = new("academy", "actor", "connection", "conversation", 1, 1);
    private static readonly IReadOnlySet<string> Keys = PentaTaskCatalog.Keys.ToHashSet();
    private static readonly Guid RequestId = Guid.Parse("a38694a1-f0df-4fc4-bd75-6e9076cfaebd");
    private static JsonElement Reply(string kind, object? plan = null, object[]? edits = null) => JsonSerializer.SerializeToElement(new {
        contract = PentaTaskDialogue.Contract, request_ref = RequestId.ToString("D"), kind, plan, edits = edits ?? [] });
    private static object Plan => new { contract = PentaTaskPlanning.Contract, base_revision = 0, steps = new[] { new {
        id = "student", tool_key = PentaOnboardingFields.Tool, tool_revision = 1,
        fields = new { StudentFirstName = new { kind = "text", value = "Synthetic" } },
        bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() } } };
    private static PentaTaskPlan Draft() => PentaTaskDialogue.Apply(Scope, RequestId, Reply("create", Plan), null, Keys, Today).Plan!;

    [Fact]
    public void Initial_missing_details_become_draft_not_false_completion()
    {
        var decision = PentaTaskDialogue.Apply(Scope, RequestId, Reply("create", Plan), null, Keys, Today);
        Assert.Equal("DRAFT", decision.Kind); Assert.Contains("Date Of Birth", decision.Message);
        Assert.Contains("No academy records", decision.Message);
        var view = PentaTaskDialogue.View(decision.Plan);
        Assert.False(view[0].GetProperty("execution_enabled").GetBoolean());
        Assert.False(view[0].TryGetProperty("scope", out _));
    }
    [Fact]
    public void Field_edits_preserve_other_details_and_state_roundtrips_with_version_and_authority()
    {
        var decision = PentaTaskDialogue.Apply(Scope, RequestId, Reply("edit", edits: [new {
            step_id="student", set=new { StudentLastName=new { kind="text", value="Person" } }, remove=Array.Empty<string>() }]), Draft(), Keys, Today);
        Assert.Equal("Synthetic", decision.Plan!.Steps[0].Fields["StudentFirstName"].GetProperty("value").GetString());
        var state = new PentaTaskStoredState(PentaTaskDialogue.Contract, 2, 1, decision.Plan);
        var restored = JsonSerializer.Deserialize<PentaTaskStoredState>(JsonSerializer.Serialize(state))!;
        Assert.Equal(2,restored.SessionVersion); Assert.Equal(Scope,restored.Plan!.Scope);
        Assert.Equal("Person",restored.Plan.Steps[0].Fields["StudentLastName"].GetProperty("value").GetString());
    }
    [Theory]
    [InlineData("execute")][InlineData("approved")][InlineData("succeeded")][InlineData("sql")]
    public void Model_cannot_authorize_or_claim_execution(string kind) => Assert.Throws<ArgumentException>(() =>
        PentaTaskDialogue.Apply(Scope,RequestId,Reply(kind),Draft(),Keys,Today));
    [Theory]
    [InlineData("status")][InlineData("unsupported")][InlineData("clarify")]
    public void Nonmutating_turn_retains_current_draft(string kind)
    {
        var current=Draft(); var next=PentaTaskDialogue.Apply(Scope,RequestId,Reply(kind),current,Keys,Today);
        Assert.Same(current,next.Plan);
    }
    [Fact]
    public void Cancel_only_discards_unexecuted_draft_and_creation_cannot_overwrite_existing_tasks()
    {
        Assert.Null(PentaTaskDialogue.Apply(Scope,RequestId,Reply("cancel"),Draft(),Keys,Today).Plan);
        Assert.Throws<ArgumentException>(()=>PentaTaskDialogue.Apply(Scope,RequestId,Reply("create",Plan),Draft(),Keys,Today));
        Assert.Throws<ArgumentException>(()=>PentaTaskDialogue.Apply(Scope,Guid.NewGuid(),Reply("create",Plan),null,Keys,Today));
    }

    [Fact]
    public void Unclear_initial_request_asks_for_outcome_without_assuming_creation()
    {
        var next = PentaTaskDialogue.Apply(Scope, RequestId, Reply("clarify"), null, Keys, Today);
        Assert.Equal("CLARIFICATION_REQUIRED", next.Kind); Assert.Null(next.Plan);
        Assert.Contains("which record or task", next.Message);
        Assert.DoesNotContain("create or update", next.Message);
        Assert.Contains("No academy records have been changed", next.Message);
    }

    private static PentaTaskPlan TwoTasks()
    {
        var student = JsonSerializer.SerializeToElement(Plan).GetProperty("steps")[0];
        var batch = JsonSerializer.SerializeToElement(new { id = "group", tool_key = PentaTaskCatalog.BatchCreate,
            tool_revision = 1, fields = new { Name = new { kind = "text", value = "Private fixture group" } },
            bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() });
        return PentaTaskDialogue.Apply(Scope, RequestId, Reply("create", new {
            contract = PentaTaskPlanning.Contract, base_revision = 0, steps = new[] { student, batch }
        }), null, Keys, Today).Plan!;
    }

    [Fact]
    public void Ambiguous_followup_identifies_pending_tasks_without_editing_or_echoing_record_data()
    {
        var current = TwoTasks();
        var next = PentaTaskDialogue.Apply(Scope, RequestId, Reply("clarify"), current, Keys, Today);
        Assert.Same(current, next.Plan);
        Assert.Contains("Which task do you mean", next.Message);
        Assert.Contains("1: student intake", next.Message); Assert.Contains("2: new batch", next.Message);
        Assert.DoesNotContain("Synthetic", next.Message); Assert.DoesNotContain("Private fixture group", next.Message);
    }

    [Fact]
    public void Clarification_does_not_reoffer_completed_work_as_an_editable_draft()
    {
        var current = TwoTasks();
        var completed = current.Steps.Select(step => new PentaTaskHostResult(Scope, step.Id, step.ToolKey,
            step.Revision, Guid.NewGuid().ToString("D"), new Dictionary<string, Guid>())).ToArray();
        var partial = PentaTaskDialogue.Apply(Scope, RequestId, Reply("clarify"), current, Keys, Today, completed.Take(1).ToArray());
        Assert.Same(current, partial.Plan); Assert.Contains("new batch", partial.Message);
        Assert.DoesNotContain("student intake", partial.Message);
        var all = PentaTaskDialogue.Apply(Scope, RequestId, Reply("clarify"), current, Keys, Today, completed);
        Assert.Same(current, all.Plan); Assert.Contains("verified saved outcomes", all.Message);
        Assert.Contains("separate approved change", all.Message);
    }

    [Fact]
    public void Unavailable_request_preserves_work_and_does_not_offer_a_manual_permission_bypass()
    {
        var current = TwoTasks();
        var next = PentaTaskDialogue.Apply(Scope, RequestId, Reply("unsupported"), current, Keys, Today);
        Assert.Equal("UNSUPPORTED", next.Kind); Assert.Same(current, next.Plan);
        Assert.Contains("I have not executed it", next.Message);
        Assert.Contains("actions your account permits", next.Message);
        Assert.DoesNotContain("not connected", next.Message);
    }

    [Theory]
    [InlineData("AcademyDesk.Enrollment.Update", "enrollment status change")]
    [InlineData("AcademyDesk.Enrollment.Transfer", "enrollment transfer")]
    public void Missing_lifecycle_details_have_a_specific_action_question(string tool, string subject)
    {
        var plan = new { contract = PentaTaskPlanning.Contract, base_revision = 0, steps = new[] { new {
            id = "change", tool_key = tool, tool_revision = 1, fields = new Dictionary<string, object>(),
            bindings = new Dictionary<string, object>(), depends_on = Array.Empty<string>() } } };
        var next = PentaTaskDialogue.Apply(Scope, RequestId, Reply("create", plan), null, Keys, Today);
        Assert.Equal("DRAFT", next.Kind); Assert.Contains(subject, next.Message);
        Assert.Contains("Enrollment Id", next.Message); Assert.Contains("No academy records", next.Message);
    }
}
