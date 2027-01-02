using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AcademyDesk.Api.Intelligence.Penta;

public interface IPentaPlatformQuestionPlanner
{
    Task<string?> InterpretAsync(Guid requestId, string text, string? previousKind, CancellationToken token);
}

public static class PentaPlatformQuestionContract
{
    public const string Protocol = "academy-platform-question.v1";
    public static bool ReadKind(string? kind) => kind is "health" or "onboarding" or "support";
    public static bool Valid(string? kind, string? previousKind) => ReadKind(kind) ||
        kind is "clarify" or "unavailable" || kind == "repeat" && ReadKind(previousKind);
    public static bool ReadsEnabled(IConfiguration config, IHostEnvironment environment) => environment.IsEnvironment("Testing") &&
        config.GetValue<bool>("Penta:Enabled") && config.GetValue<bool>("Penta:PlatformReadsEnabled");
    public static bool ConversationEnabled(IConfiguration config, IHostEnvironment environment) => ReadsEnabled(config, environment) &&
        config.GetValue<bool>("Penta:PlatformConversationEnabled");
}

public sealed class PentaPlatformQuestionPlanner(HttpClient http, IConfiguration config, IHostEnvironment environment) : IPentaPlatformQuestionPlanner
{
    public async Task<string?> InterpretAsync(Guid requestId, string text, string? previousKind, CancellationToken token)
    {
        if (!PentaPlatformQuestionContract.ConversationEnabled(config, environment) ||
            !Uri.TryCreate(config["Penta:PlatformConversation:BaseUrl"], UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != "http" || endpoint.Host != "127.0.0.1" || endpoint.AbsolutePath != "/" ||
            endpoint.UserInfo != "" || endpoint.Query != "" || endpoint.Fragment != "") return null;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(125));
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "v1/platform-question/interpret")) {
                Content = JsonContent.Create(new { contract = PentaPlatformQuestionContract.Protocol,
                    request_ref = requestId.ToString("D"), text, previous_kind = previousKind })
            };
            message.Headers.Accept.ParseAdd("application/json");
            message.Headers.AcceptEncoding.ParseAdd("identity");
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode != HttpStatusCode.OK ||
                !response.Headers.TryGetValues("X-Penta-Platform-Contract", out var versions) ||
                !versions.SequenceEqual([PentaPlatformQuestionContract.Protocol]) ||
                MiniRuntimeIdentity.FromHeaders(response.Headers) is null ||
                !SingleHash(response, "X-Penta-Platform-Source") || !SingleHash(response, "X-Penta-Platform-Prompt")) return null;

            var body = await PentaMiniProvider.BoundedJsonAsync(response.Content, deadline.Token, 1024);
            if (body.ValueKind != JsonValueKind.Object || !body.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                    ["contract", "kind", "request_ref"]) ||
                body.GetProperty("contract").GetString() != PentaPlatformQuestionContract.Protocol ||
                body.GetProperty("request_ref").GetString() != requestId.ToString("D")) return null;
            var kind = body.GetProperty("kind").GetString();
            return PentaPlatformQuestionContract.Valid(kind, previousKind) ? kind : null;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool SingleHash(HttpResponseMessage response, string header) => response.Headers.TryGetValues(header, out var values) &&
        values.Count() == 1 && values.Single().Length == 64 && values.Single().All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
