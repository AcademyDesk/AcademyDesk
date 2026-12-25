using System.Net;
using System.Text;
using System.Text.Json;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaPortalQuestionPlan(string Kind, string? ReadKind, string? LearnerName, bool UsePrevious);
public sealed record PentaPortalQuestionOutcome(PentaPortalQuestionPlan? Plan, string? Error = null,
    MiniRuntimeIdentity? Runtime = null, string? Source = null, string? Prompt = null);
public interface IPentaPortalQuestionPlanner
{
    Task<PentaPortalQuestionOutcome> InterpretAsync(Guid request, string text, string? previousKind, CancellationToken token);
}
public static class PentaPortalQuestionContract
{
    public const string Version = "academy-portal-question.v1";
    public static bool ReadKind(string? kind) => kind is "next-class" or "due-work" or "outstanding-fees";
    public static string? ExplicitReference(string text)
    {
        // Source grounding only; never choose a tool, permission or stored record.
        var match = System.Text.RegularExpressions.Regex.Match(text, @"\bfor[ \t]+([^\r\n?!]+)[?.!]*\s*$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (!match.Success) return null;
        var name = match.Groups[1].Value.Trim().TrimEnd('.', '?', '!').Trim();
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return name.Length <= 80 && words.Length is >= 2 and <= 5 && words.All(word => char.IsUpper(word[0]) &&
            word.All(c => char.IsLetter(c) || c is '-' or '\'' or '’')) ? name : null;
    }
    public static bool Valid(PentaPortalQuestionPlan? plan, string text, string? previousKind)
    {
        if (previousKind is not null && !ReadKind(previousKind)) return false;
        if (plan is null || plan.Kind is not ("read" or "clarify" or "unavailable")) return false;
        if (plan.Kind != "read") return plan is { ReadKind: null, LearnerName: null, UsePrevious: false };
        if (!ReadKind(plan.ReadKind) || plan.UsePrevious && (previousKind is null || plan.LearnerName is not null)) return false;
        if (ExplicitReference(text) is { } literal && (plan.LearnerName != literal || plan.UsePrevious)) return false;
        if (plan.LearnerName is not { } name) return true;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || name.Any(char.IsControl) || Guid.TryParse(name, out _)) return false;
        for (var start = text.IndexOf(name, StringComparison.Ordinal); start >= 0; start = text.IndexOf(name, start + 1, StringComparison.Ordinal))
            if ((start == 0 || !char.IsLetterOrDigit(text[start - 1]) || !char.IsLetterOrDigit(name[0])) &&
                (start + name.Length == text.Length || !char.IsLetterOrDigit(text[start + name.Length]) || !char.IsLetterOrDigit(name[^1]))) return true;
        return false;
    }
}

/// <summary>Private local interpretation only; no record names/IDs from the host, retries or domain dispatch.</summary>
public sealed class PentaPortalQuestionPlanner(HttpClient http, IConfiguration config, IHostEnvironment environment) : IPentaPortalQuestionPlanner
{
    private Uri? Endpoint => environment.IsEnvironment("Testing") && config.GetValue<bool>("Penta:Enabled") &&
        config.GetValue<bool>("Penta:PortalReadsEnabled") && config.GetValue<bool>("Penta:PortalConversationEnabled") &&
        Uri.TryCreate(config["Penta:PortalConversation:BaseUrl"], UriKind.Absolute, out var uri) && uri.Scheme == "http" &&
        uri.Host == "127.0.0.1" && uri.AbsolutePath == "/" && uri.UserInfo == "" && uri.Query == "" && uri.Fragment == "" ? uri : null;
    public async Task<PentaPortalQuestionOutcome> InterpretAsync(Guid request, string text, string? previousKind, CancellationToken token)
    {
        if (Endpoint is not { } endpoint) return new(null, "Disabled");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token); deadline.CancelAfter(TimeSpan.FromSeconds(125));
        try
        {
            var body = JsonSerializer.Serialize(new { contract = PentaPortalQuestionContract.Version, request_ref = request.ToString("D"), text, previous_kind = previousKind });
            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "v1/portal-question/interpret")) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            message.Headers.Accept.ParseAdd("application/json"); message.Headers.AcceptEncoding.ParseAdd("identity");
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode != HttpStatusCode.OK || !response.Headers.TryGetValues("X-Penta-Portal-Contract", out var contract) ||
                !contract.SequenceEqual(new[] { PentaPortalQuestionContract.Version })) return new(null, "Unavailable");
            var runtime = MiniRuntimeIdentity.FromHeaders(response.Headers); var source = Hash(response, "X-Penta-Portal-Source"); var prompt = Hash(response, "X-Penta-Portal-Prompt");
            if (runtime is null || source is null || prompt is null) return new(null, "RuntimeIdentityFailed");
            var value = await PentaMiniProvider.BoundedJsonAsync(response.Content, deadline.Token, 2048);
            if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Select(x => x.Name).Order().SequenceEqual(
                new[] { "contract", "kind", "learner_name", "read_kind", "request_ref", "use_previous" }) == false ||
                value.GetProperty("contract").GetString() != PentaPortalQuestionContract.Version || value.GetProperty("request_ref").GetString() != request.ToString("D")) return new(null, "SchemaFailed");
            var plan = new PentaPortalQuestionPlan(value.GetProperty("kind").GetString()!, value.GetProperty("read_kind").GetString(),
                value.GetProperty("learner_name").GetString(), value.GetProperty("use_previous").GetBoolean());
            return PentaPortalQuestionContract.Valid(plan, text, previousKind) ? new(plan, Runtime: runtime, Source: source, Prompt: prompt) : new(null, "SchemaFailed");
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        { return new(null, error is OperationCanceledException ? "Timeout" : "Unavailable"); }
    }
    private static string? Hash(HttpResponseMessage response, string key) => response.Headers.TryGetValues(key, out var values) && values.Count() == 1 &&
        values.Single().Length == 64 && values.Single().All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f') ? values.Single() : null;
}
