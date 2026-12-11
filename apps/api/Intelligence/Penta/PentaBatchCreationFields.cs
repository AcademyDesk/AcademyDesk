using System.Globalization;
using System.Text.Json;
using AcademyDesk.Api.Controllers;

namespace AcademyDesk.Api.Intelligence.Penta;

/// <summary>Strict host projection; references must still be resolved and authorized by SQL.</summary>
internal static class PentaBatchCreationFields
{
    internal static CreateBatchRequest? Read(string? payload)
    {
        if (payload is null || payload.Length > 10000) return null;
        try
        {
            using var document = JsonDocument.Parse(PentaOperationalPayload.Canonicalize(payload));
            var root = document.RootElement;
            if (root.GetProperty("tool_key").GetString() != PentaTaskCatalog.BatchCreate || root.GetProperty("tool_revision").GetInt64() != 1) return null;
            var fields = root.GetProperty("fields");
            var allowed = new[] { "Name", "BatchCode", "CourseId", "TeacherId", "BranchId", "Capacity", "WaitlistCapacity", "DeliveryMode",
                "MeetingPattern", "RoomName", "EnrollmentStatus", "AdminNotes", "StartDate", "EndDate", "ClassType", "SessionMinutes",
                "SessionsPerWeek", "MeetingDaysJson", "MeetingLink" };
            if (fields.EnumerateObject().Any(x => !allowed.Contains(x.Name, StringComparer.Ordinal))) return null;
            var name = Text("Name", 200); var course = Reference("CourseId"); var capacity = Integer("Capacity", 1, 1000);
            if (name is null || course is null || capacity is null) return null;
            var mode = Text("DeliveryMode", 30) ?? "InPerson";
            var status = Text("EnrollmentStatus", 30) ?? "Open";
            if (mode is not ("InPerson" or "Online" or "Hybrid") || status is not ("Open" or "Waitlist" or "Closed")) return null;
            var link = Text("MeetingLink", 1000);
            if (link is not null && (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                string.IsNullOrEmpty(uri.Host) || uri.UserInfo.Length != 0)) return null;
            if (mode is "Online" or "Hybrid" && link is null) return null;
            var start = Date("StartDate"); var end = Date("EndDate");
            if (start.HasValue && end.HasValue && end < start) return null;
            return new(name, Text("BatchCode", 50), course.Value, Reference("TeacherId"), Reference("BranchId"), capacity.Value,
                Integer("WaitlistCapacity", 0, 1000) ?? 0, mode, Text("MeetingPattern", 240), Text("RoomName", 120), status,
                Text("AdminNotes", 2000, multiline: true), start, end, Text("ClassType", 30) ?? "Group",
                Integer("SessionMinutes", 1, int.MaxValue) ?? 60, Integer("SessionsPerWeek", 1, int.MaxValue) ?? 1,
                Text("MeetingDaysJson", 500), link);

            JsonElement? Field(string key, string kind)
            {
                if (!fields.TryGetProperty(key, out var value)) return null;
                if (value.GetProperty("kind").GetString() != kind) throw new ArgumentException();
                return value.GetProperty("value");
            }
            string? Text(string key, int max, bool multiline = false)
            {
                if (Field(key, "text") is not { } value) return null;
                var text = value.GetString()!.Trim();
                if (text.Length > max || text.Any(c => char.IsControl(c) && !(multiline && c is '\r' or '\n' or '\t'))) throw new ArgumentException();
                return text.Length == 0 ? null : text;
            }
            Guid? Reference(string key)
            {
                if (Field(key, "reference") is not { } value) return null;
                var text = value.GetString();
                if (!Guid.TryParseExact(text, "D", out var id) || id == Guid.Empty || id.ToString("D") != text) throw new ArgumentException();
                return id;
            }
            int? Integer(string key, int min, int max)
            {
                if (Field(key, "integer") is not { } value) return null;
                if (!value.TryGetInt32(out var number) || number < min || number > max) throw new ArgumentException();
                return number;
            }
            DateOnly? Date(string key)
            {
                if (Field(key, "date") is not { } value) return null;
                if (!DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) throw new ArgumentException();
                return date;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or JsonException or InvalidOperationException or FormatException) { return null; }
    }
}
