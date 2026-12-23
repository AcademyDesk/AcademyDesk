using System.Text.Json;

namespace AcademyDesk.Api.Intelligence.Penta;

internal sealed record PentaSharedContext(PentaQueryContext Query, string LastLane,
    string? PendingText = null, DateTime? PendingExpiresAtUtc = null, string? PendingQuestion = null);

internal static class PentaSharedConversation
{
    internal const string Contract = "academy-conversation-route.v1";
    internal static PentaSharedContext Empty => new(PentaQueryContext.Empty, "none");
    internal static bool Valid(PentaSharedContext? state) => state is null ||
        PentaQueryContract.ValidContext(state.Query) && state.LastLane is "none" or "read" or "task" &&
        (state.PendingText is null ? state.PendingExpiresAtUtc is null && state.PendingQuestion is null :
         state.PendingText is { Length: > 0 and <= 1800 } && state.PendingExpiresAtUtc is { Kind: DateTimeKind.Utc } &&
         (state.PendingQuestion is null || state.PendingQuestion is { Length: > 0 and <= 800 } && !state.PendingQuestion.Any(char.IsControl)) &&
         !state.PendingText.Any(c => char.IsControl(c) && c is not '\n' and not '\t' and not '\r'));
    internal static bool ValidRoute(JsonElement value, string request) => value.ValueKind == JsonValueKind.Object &&
        value.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(new[] { "contract", "request_ref", "resume", "route" }) &&
        value.GetProperty("contract").ValueKind == JsonValueKind.String && value.GetProperty("request_ref").ValueKind == JsonValueKind.String &&
        value.GetProperty("route").ValueKind == JsonValueKind.String && value.GetProperty("contract").GetString() == Contract && value.GetProperty("request_ref").GetString() == request &&
        value.GetProperty("route").GetString() is "read" or "task" or "clarify" or "mixed" &&
        value.GetProperty("resume").ValueKind is JsonValueKind.True or JsonValueKind.False;
    internal static JsonElement Request(Guid request, string text, PentaTaskPlan? plan,
        PentaSharedContext state, IReadOnlyList<PentaTaskHostResult> completed, DateTime now) =>
        JsonSerializer.SerializeToElement(new { contract = Contract, request_ref = request.ToString("D"), text,
            context = new { last_lane = state.LastLane, read_entity = state.Query.Entity,
                pending_text = state.PendingExpiresAtUtc > now ? state.PendingText : null,
                pending_question = state.PendingExpiresAtUtc > now ? state.PendingQuestion : null,
                unfinished_entities = plan?.Steps.Where(s => !completed.Any(c => c.StepId == s.Id)).Select(s =>
                    s.ToolKey == PentaOnboardingFields.Tool ? "student" : s.ToolKey == PentaTeacherCreationFields.Tool ? "teacher" :
                    s.ToolKey == PentaTaskCatalog.BatchCreate ? "batch" : s.ToolKey.StartsWith("AcademyDesk.Enrollment.", StringComparison.Ordinal) ? "enrollment" :
                    s.ToolKey == PentaPaymentFields.Tool ? "payment" : "session").ToArray() ?? Array.Empty<string>() } });
    internal static string? Resume(string input, PentaSharedContext context, bool resume, DateTime now)
    {
        if (!resume) return input;
        if (context.PendingText is null || context.PendingExpiresAtUtc <= now) return null;
        var combined = $"Unresolved request: {context.PendingText}\nUser clarification: {input}";
        return combined.Length <= 2000 ? combined : null;
    }
}
