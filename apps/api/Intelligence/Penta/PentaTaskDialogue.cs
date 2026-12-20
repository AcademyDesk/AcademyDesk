using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcademyDesk.Api.Intelligence.Penta;

internal sealed record PentaTaskDecision(string Kind, PentaTaskPlan? Plan, string Message);

internal static class PentaTaskDialogue
{
    internal const string Contract = "academy-task-dialogue.v1";
    internal const string OutcomeContract = "academy-task-outcomes.v1";

    internal static JsonElement Request(Guid requestId, string text, PentaTaskPlan? current,
        IReadOnlySet<string> permitted, DateOnly today, IReadOnlyList<PentaTaskHostResult>? results = null) => JsonSerializer.SerializeToElement(new {
            contract = Contract, request_ref = requestId.ToString("D"), text,
            outcome_context = results is null ? null : new { contract = OutcomeContract,
                completed = results.Select(result => new { step_id = result.StepId, tool_key = result.ToolKey,
                    step_revision = result.DraftRevision, receipt_ref = result.ReceiptRef }).ToArray() },
            catalog = PentaTaskRuntimeAccess.Describe(permitted, today),
            tasks = current?.Steps.Select(step => new { id = step.Id, tool_key = step.ToolKey,
                revision = step.Revision, fields = step.Fields,
                bindings = step.Bindings.ToDictionary(x => x.Key, x => new { step_id = x.Value.StepId, output = x.Value.Output }),
                depends_on = step.Dependencies }).ToArray() ?? [] }, new JsonSerializerOptions {
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });

    internal static PentaTaskDecision Apply(PentaOperationalScope scope, Guid requestId, JsonElement reply,
        PentaTaskPlan? current, IReadOnlySet<string> permitted, DateOnly today,
        IReadOnlyList<PentaTaskHostResult>? committedResults = null)
    {
        committedResults ??= [];
        try
        {
            Require(reply, "contract", "request_ref", "kind", "plan", "edits");
            if (reply.GetProperty("contract").GetString() != Contract || reply.GetProperty("request_ref").GetString() != requestId.ToString("D")) throw Invalid();
            var kind = reply.GetProperty("kind").GetString();
            var proposed = reply.GetProperty("plan"); var edits = reply.GetProperty("edits");
            if (edits.ValueKind != JsonValueKind.Array || edits.GetArrayLength() > PentaTaskPlanning.MaximumSteps) throw Invalid();
            if (kind == "create") {
                if (current is not null || proposed.ValueKind != JsonValueKind.Object || edits.GetArrayLength() != 0) throw Invalid();
                var plan = PentaTaskPlanning.Create(scope, proposed.GetRawText(), permitted, today);
                return new("DRAFT", plan, Present(plan));
            }
            if (proposed.ValueKind != JsonValueKind.Null) throw Invalid();
            if (kind == "edit") {
                if (current is null || edits.GetArrayLength() == 0) throw Invalid();
                var plan = current; var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var edit in edits.EnumerateArray()) {
                    Require(edit, "step_id", "set", "remove");
                    var id = edit.GetProperty("step_id").GetString()!;
                    if (!seen.Add(id)) throw Invalid();
                    var fields = JsonSerializer.Serialize(new { set = edit.GetProperty("set"), remove = edit.GetProperty("remove") });
                    plan = PentaTaskPlanning.Edit(plan, id, plan.Revision, fields, permitted, today, committedResults);
                }
                return new("DRAFT", plan, Present(plan, committedResults));
            }
            if (edits.GetArrayLength() != 0) throw Invalid();
            return kind switch {
                "clarify" => new("CLARIFICATION_REQUIRED", current, Clarification(current, committedResults)),
                "status" => new("STATUS", current, current is null ? "There is no task draft in this conversation yet." : Present(current, committedResults)),
                // This endpoint ONLY owns drafts. It has no dispatch/approval operation.
                "cancel" when committedResults.Count > 0 => new("UNSUPPORTED", current,
                    "Completed work is saved. Cancel pending operations individually; changing completed records needs a separate approved action."),
                "cancel" => new("CANCELLED", null, "The pending draft has been cancelled. No academy records were changed."),
                "unsupported" => new("UNSUPPORTED", current,
                    "That request is outside the operations available in this conversation. I have not executed it. " +
                    "Your existing draft and saved work are retained. Manual remains available for actions your account permits."),
                _ => throw Invalid() };
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException or KeyNotFoundException)
        { throw Invalid(); }
    }

    internal static string Present(PentaTaskPlan plan, IReadOnlyList<PentaTaskHostResult>? committedResults = null)
    {
        var done = (committedResults ?? []).Select(x => x.StepId).ToHashSet(StringComparer.Ordinal);
        var pending = plan.Steps.Where(x => !done.Contains(x.Id)).ToArray();
        var issues = pending.SelectMany(step => step.Issues.Select(issue => (step, issue))).Take(3).ToArray();
        var prefix = done.Count > 0 ? $"{done.Count} of {plan.Steps.Count} tasks have verified saved outcomes. " :
            $"I have kept {plan.Steps.Count} related task{(plan.Steps.Count == 1 ? "" : "s")} in your draft. ";
        if (pending.Length == 0) return prefix + "All planned work is complete.";
        if (issues.Length == 0) return prefix + (done.Count > 0 ? "The remaining work needs backend validation and approval." :
            "The draft is ready for backend validation and review. Nothing has been executed.");
        var first = issues[0];
        var subject = Subject(first.step.ToolKey);
        var question = first.issue.Field is { } field ? $"For the {subject}, please provide {Regex.Replace(field, "(?<=[a-z])(?=[A-Z])", " ")}." :
            $"For the {subject}: {first.issue.Message}";
        var upcoming = issues.Skip(1).Where(row => row.issue.Field is not null).Select(row => Regex.Replace(row.issue.Field!, "(?<=[a-z])(?=[A-Z])", " ")).ToArray();
        return prefix + question + (upcoming.Length > 0 ? " After that, we will collect " + string.Join(" and ", upcoming) + "." : "") +
            (done.Count == 0 ? " No academy records have been changed." : " Completed work is retained.");
    }

    private static string Clarification(PentaTaskPlan? plan, IReadOnlyList<PentaTaskHostResult> committed)
    {
        if (plan is null) return "What would you like help with, and which record or task do you mean? " +
            "Tell me the outcome you want and any details you already have. No academy records have been changed.";
        var done = committed.Select(result => result.StepId).ToHashSet(StringComparer.Ordinal);
        var pending = plan.Steps.Select((step, index) => (step, number: index + 1))
            .Where(row => !done.Contains(row.step.Id)).ToArray();
        if (pending.Length == 0) return "The work in this plan already has verified saved outcomes. " +
            "Would you like to check those results or start a separate task? Completed records need a separate approved change.";
        var question = pending.Length == 1 ? $"What would you like to change or add to the {Subject(pending[0].step.ToolKey)}? " :
            "Which task do you mean: " + string.Join("; ", pending.Take(5).Select(row => $"{row.number}: {Subject(row.step.ToolKey)}")) +
            (pending.Length > 5 ? "; or another task in this plan" : "") + "? ";
        return question + "Tell me the detail or outcome you want. Your saved work and existing draft are retained.";
    }

    private static string Subject(string key) => key switch {
        PentaOnboardingFields.Tool => "student intake", PentaTeacherCreationFields.Tool => "new teacher",
        PentaTaskCatalog.BatchCreate => "new batch", PentaEnrollmentFields.CreateTool => "enrollment",
        PentaEnrollmentFields.UpdateTool => "enrollment status change", PentaEnrollmentFields.TransferTool => "enrollment transfer",
        PentaTaskCatalog.ClassCreate => "class scheduling", PentaTaskCatalog.ClassReschedule => "class rescheduling",
        PentaPaymentFields.Tool => "payment recording", _ => "task" };

    internal static JsonElement View(PentaTaskPlan? plan, IReadOnlyList<PentaTaskHostResult>? committedResults = null) => JsonSerializer.SerializeToElement(plan?.Steps.Select(step => new {
        id = step.Id, tool_key = step.ToolKey, revision = step.Revision, fields = step.Fields,
        bindings = step.Bindings.ToDictionary(x => x.Key, x => new { step_id = x.Value.StepId, output = x.Value.Output }),
        depends_on = step.Dependencies, issues = step.Issues.Select(x => new { field = x.Field, code = x.Code, message = x.Message }),
        status = committedResults?.Any(x => x.StepId == step.Id) == true ? "succeeded" :
            step.Issues.Count == 0 && step.Dependencies.Count > 0 && step.Dependencies.All(id => committedResults?.Any(x => x.StepId == id) == true)
                ? "ready-for-host-validation" : step.Status, execution_enabled = false }).ToArray() ?? []);

    private static void Require(JsonElement value, params string[] expected)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Invalid();
        var names = value.EnumerateObject().Select(x => x.Name).ToArray();
        if (names.Length != expected.Length || names.Distinct(StringComparer.Ordinal).Count() != names.Length || names.Except(expected, StringComparer.Ordinal).Any()) throw Invalid();
    }
    private static ArgumentException Invalid() => new("PENTA could not validate the task interpretation.");
}
