using System.Text.RegularExpressions;

namespace AcademyDesk.Api.Intelligence.Penta;

/// <summary>Denial-only semantic assertions, never intent extraction/authority.
/// Unknown/mixed language is left to the planner; explicit conflicts fail closed.</summary>
public static class PentaQueryIntentGuard
{
    private static readonly TimeSpan Bound = TimeSpan.FromMilliseconds(50);
    public static bool Compatible(string text, PentaQueryPlan? plan, PentaQueryContext? context = null)
    {
        if (!PentaQueryContract.ValidPlan(plan)) return false;
        if (plan!.Kind is "clarify" or "unsupported") return true;
        if (!DistinctRequestedRoles(text, plan, context)) return false;
        var mentioned = new[] { ("teacher", @"\b(?:teachers?|faculty|teaching staff)\b"),
            ("student", @"\b(?:students?|learners?|pupils?)\b"), ("batch", @"\b(?:batch|batches)\b"),
            ("session", @"\b(?:classes|class|sessions?|calendar|schedule)\b"),
            ("attendance", @"\b(?:attendance|absent|absences|unmarked)\b") }
            .Where(pair => Regex.IsMatch(text, pair.Item2, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound)).Select(x => x.Item1).ToArray();
        var financial = Regex.IsMatch(text, @"\b(?:fees?|balances?|dues?|owe|owing|outstanding)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound);
        var target = plan.Entity == "student-fees" ? "student" : plan.Entity;
        // Teacher/batch names can qualify a calendar search; those directory
        // tools must not replace a request that explicitly asks for classes.
        if (mentioned.Contains("attendance") && target != "attendance") return false;
        if (mentioned.Contains("session") && target is not ("session" or "attendance")) return false;
        // This calendar slice has batch/teacher predicates, not enrollment joins.
        if (target == "session" && mentioned.Contains("student")) return false;
        if (mentioned.Length == 1 && target != mentioned[0]) return false;
        if (financial && plan.Entity != "student-fees") return false;
        // Do not disclose balances on a generic directory query. An explicit
        // fee question or a current financial follow-up must justify that view.
        if (plan.Entity == "student-fees" && !financial && mentioned.Length > 0) return false;
        if (plan.Entity == "student-fees" && !financial && context?.Entity != "student-fees") return false;
        if (target == "attendance" && (
            mentioned.Contains("teacher") && !mentioned.Contains("session") && !mentioned.Contains("batch") ||
            Regex.IsMatch(text, @"\b(?:unmarked|mark|record|submit|save|set|percentage|rate|count|total|average)\b|\bhow many\b|\bnot (?:yet )?marked\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound))) return false;
        if (Regex.IsMatch(text, @"\b(?:cancel|book|schedule|update|edit|change|add|assign)\s+(?:(?:a|an|the|new|this|that)\s+){0,3}(?:class(?:es)?|sessions?|lessons?|batch(?:es)?|students?|teachers?)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound)) return false;
        // A known unsupported operational request cannot be presented as a
        // successful read, even if a model returns a structurally valid plan.
        return !Regex.IsMatch(text, @"\b(?:create|delete|enroll|reschedule|payroll|salary|invoice|payments?|send|export|phone|email|address|password|compensation)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound);
    }

    // Denial only: the model cannot assign a newly supplied name to multiple
    // identities without explicit role intent. Keep legitimate retained filters
    // and explicit equal-label teacher/batch/student requests. No lookup, ID
    // inference, rewriting or silent filter removal occurs at this boundary.
    private static bool DistinctRequestedRoles(string text, PentaQueryPlan plan, PentaQueryContext? context)
    {
        if (plan.Kind != "search" || plan.Entity is not ("session" or "attendance")) return true;
        var roles = plan.Entity == "session"
            ? new Dictionary<string, string> { ["name"] = @"\b(?:batch|batches|groups?)\b", ["teacher"] = @"\b(?:teachers?|faculty|instructors?)\b" }
            : new Dictionary<string, string> { ["name"] = @"\b(?:students?|learners?|pupils?)\b", ["batch"] = @"\b(?:batch|batches|groups?)\b", ["teacher"] = @"\b(?:teachers?|faculty|instructors?)\b" };
        var changed = plan.Filters.Where(pair => roles.ContainsKey(pair.Key) &&
            !(context?.Entity == plan.Entity && context.Filters.TryGetValue(pair.Key, out var old) &&
                string.Equals(old.Trim(), pair.Value.Trim(), StringComparison.OrdinalIgnoreCase)));
        foreach (var duplicate in changed.GroupBy(pair => pair.Value.Trim(), StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            if (!text.Contains(duplicate.Key, StringComparison.OrdinalIgnoreCase) || duplicate.Any(pair =>
                !Regex.IsMatch(text, roles[pair.Key], RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Bound))) return false;
        return true;
    }
}
