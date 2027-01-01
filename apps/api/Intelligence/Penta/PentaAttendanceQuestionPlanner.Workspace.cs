using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace AcademyDesk.Api.Intelligence.Penta;

public sealed record PentaTeacherWorkspaceIntent(string Kind, string? BatchName)
{
    public const string Protocol = "academy-teacher-workspace-question.v1";

    public bool IsValid(string text) =>
        Kind is "next-class" or "upcoming-classes" or "roster" or "attendance" or "clarify" or "unavailable" &&
        (BatchName is null || Kind == "roster" && BatchName.Trim().Length >= 2 && !Guid.TryParse(BatchName, out _) &&
            PentaAttendanceQuestionContract.Literal(text, BatchName, 80));
}

public sealed partial class PentaAttendanceQuestionPlanner
{
    public async Task<PentaTeacherWorkspaceIntent?> RouteWorkspaceAsync(Guid request, string text, CancellationToken token)
    {
        if (Endpoint is not { } endpoint || !config.GetValue<bool>("Penta:TeacherWorkspaceReadsEnabled")) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(125));
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "v1/teacher-workspace/interpret")) {
                Content = JsonContent.Create(new { contract = PentaTeacherWorkspaceIntent.Protocol, request_ref = request.ToString("D"), text })
            };
            message.Headers.Accept.ParseAdd("application/json");
            message.Headers.AcceptEncoding.ParseAdd("identity");
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK ||
                !response.Headers.TryGetValues("X-Penta-Teacher-Contract", out var versions) ||
                !versions.SequenceEqual([PentaTeacherWorkspaceIntent.Protocol]) ||
                MiniRuntimeIdentity.FromHeaders(response.Headers) is null ||
                Hash(response, "X-Penta-Teacher-Source") is null || Hash(response, "X-Penta-Teacher-Prompt") is null) return null;
            var value = await PentaMiniProvider.BoundedJsonAsync(response.Content, timeout.Token, 2048);
            if (value.ValueKind != JsonValueKind.Object || !value.EnumerateObject().Select(x => x.Name).Order().SequenceEqual(
                    ["batch_name", "contract", "kind", "request_ref"]) ||
                value.GetProperty("contract").GetString() != PentaTeacherWorkspaceIntent.Protocol ||
                value.GetProperty("request_ref").GetString() != request.ToString("D")) return null;
            var intent = new PentaTeacherWorkspaceIntent(value.GetProperty("kind").GetString()!, value.GetProperty("batch_name").GetString());
            return intent.IsValid(text) ? intent : null;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
