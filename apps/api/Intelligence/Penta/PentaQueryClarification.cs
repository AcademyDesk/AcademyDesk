using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcademyDesk.Api.Intelligence.Penta;

// Host-private, encrypted continuation data. It never grants a tool, carries
// record IDs or changes the public query/receipt schema.
internal sealed record PentaQueryPending(string Text, PentaQueryContext Context, DateTime ExpiresAtUtc);
internal sealed record PentaQueryInput(string Text, PentaQueryContext Context, bool Resumed);

internal static class PentaQueryClarification
{
    internal static bool Valid(PentaQueryPending? pending) => pending is null ||
        pending.Text is { Length: > 0 and <= 1800 } && !string.IsNullOrWhiteSpace(pending.Text) &&
        !pending.Text.Any(c => char.IsControl(c) && c is not '\n' and not '\t') &&
        PentaQueryContract.ValidContext(pending.Context) && pending.Context.ResultIds.Length == 0 &&
        pending.ExpiresAtUtc.Kind == DateTimeKind.Utc && JsonSerializer.Serialize(pending).Length <= 2400;

    internal static PentaQueryInput Resolve(string text, PentaQueryContext context, PentaQueryPending? pending, DateTime now)
    {
        // A literal role answer completes an unresolved question. A fresh prompt
        // starts a new task; old questions are never silently concatenated to it.
        // This selects no tool/ID: the planner and host still verify the whole goal.
        if (pending is null || !Valid(pending) || pending.ExpiresAtUtc <= now || text.Length > 50 ||
            !Regex.IsMatch(text.Trim(), @"\A(?:(?:a|the|i mean|it is)\s+)?(?:teacher|student|learner|batch|class)(?:\s+please)?[.!]?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))) return new(text, context, false);
        return new($"Unresolved academy request: {pending.Text}\nThe user clarifies the requested role: {text.Trim()}",
            pending.Context, true);
    }

    internal static PentaQueryPending? Retain(PentaQueryInput input, PentaQueryPending? prior,
        string? proposedKind, string resultKind, DateTime now, DateTime sessionExpiry)
    {
        if (input.Resumed && resultKind is ("ERROR" or "CLARIFICATION_REQUIRED"))
            return prior is not null && prior.ExpiresAtUtc > now ? prior : null;
        if (proposedKind != "clarify" || resultKind != "CLARIFICATION_REQUIRED") return null;
        var context = input.Context with { Filters = new(input.Context.Filters), ResultIds = [] };
        var expires = now.AddMinutes(15) < sessionExpiry ? now.AddMinutes(15) : sessionExpiry;
        var pending = new PentaQueryPending(input.Text, context, expires);
        return Valid(pending) ? pending : null;
    }
}
