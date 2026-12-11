using System.Text.Json;
using System.Text.Json.Nodes;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaBatchCreationFieldsTests
{
    [Fact]
    public void Preparation_uses_visible_conversation_version_without_guessing_the_internal_plan_revision()
    {
        var input = JsonSerializer.Deserialize<PentaBatchPreparation>("{\"expectedVersion\":1,\"stepId\":\"batch\"}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(1, input.ExpectedVersion); Assert.Equal("batch", input.StepId); Assert.Null(input.PlanRevision);
    }
    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Synthetic batch gate";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Theory]
    [InlineData("Testing", null, true, true, false)]
    [InlineData("Testing", false, true, true, false)]
    [InlineData("Testing", true, true, true, true)]
    [InlineData("Development", true, true, true, false)]
    [InlineData("Production", true, true, true, false)]
    [InlineData("Testing", true, false, true, false)]
    [InlineData("Testing", true, true, false, false)]
    public void Batch_gate_is_independent_default_off_and_Testing_only(string environment, bool? batch, bool enabled, bool tasks, bool expected)
    {
        var values = new Dictionary<string, string?> { ["Penta:Enabled"] = enabled.ToString(), ["Penta:Tasks:Enabled"] = tasks.ToString() };
        if (batch.HasValue) values["Penta:Tasks:BatchCreationEnabled"] = batch.ToString();
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var access = new PentaTaskRuntimeAccess(null!, null!, null!, config, new Host(environment));
        Assert.Equal(expected, access.BatchCreationEnabled);
    }
    private static JsonObject Typed(string kind, object value) => new() { ["kind"] = kind, ["value"] = JsonSerializer.SerializeToNode(value) };
    private static JsonObject Fields() => new() { ["Name"] = Typed("text", "  Mathematics  "),
        ["CourseId"] = Typed("reference", "11111111-1111-4111-8111-111111111111"), ["Capacity"] = Typed("integer", 12) };
    private static string Payload(JsonObject fields, string tool = PentaTaskCatalog.BatchCreate, long revision = 1) =>
        new JsonObject { ["tool_key"] = tool, ["tool_revision"] = revision, ["fields"] = fields.DeepClone() }.ToJsonString();

    [Fact]
    public void Required_fields_project_to_trimmed_domain_request_and_optional_defaults()
    {
        var request = Assert.IsType<AcademyDesk.Api.Controllers.CreateBatchRequest>(PentaBatchCreationFields.Read(Payload(Fields())));
        Assert.Equal("Mathematics", request.Name); Assert.Equal(12, request.Capacity); Assert.Equal("InPerson", request.DeliveryMode);
        Assert.Null(request.TeacherId); Assert.Null(request.BranchId); Assert.Null(request.MeetingLink); Assert.Null(request.RoomName);
        Assert.Equal(60, request.SessionMinutes); Assert.Equal(1, request.SessionsPerWeek); Assert.Equal("Open", request.EnrollmentStatus);
    }

    [Theory]
    [InlineData("TenantId")]
    [InlineData("ActorId")]
    [InlineData("Role")]
    [InlineData("ApprovalId")]
    [InlineData("Status")]
    [InlineData("Sql")]
    public void Model_cannot_supply_scope_authority_execution_or_unknown_fields(string key)
    {
        var fields = Fields(); fields[key] = Typed("text", "untrusted"); Assert.Null(PentaBatchCreationFields.Read(Payload(fields)));
    }

    [Theory]
    [InlineData("Name", "text", "")]
    [InlineData("CourseId", "text", "11111111-1111-4111-8111-111111111111")]
    [InlineData("CourseId", "reference", "not-a-guid")]
    [InlineData("CourseId", "reference", "00000000-0000-0000-0000-000000000000")]
    [InlineData("Capacity", "text", "12")]
    [InlineData("DeliveryMode", "text", "online")]
    [InlineData("DeliveryMode", "text", "Other")]
    [InlineData("MeetingLink", "text", "javascript:alert(1)")]
    [InlineData("MeetingLink", "text", "https://user:secret@example.invalid")]
    [InlineData("EnrollmentStatus", "text", "Approved")]
    public void Malformed_or_unsupported_values_fail_closed(string key, string kind, string value)
    {
        var fields = Fields(); fields[key] = Typed(kind, value); Assert.Null(PentaBatchCreationFields.Read(Payload(fields)));
    }

    [Theory]
    [InlineData("Online")]
    [InlineData("Hybrid")]
    public void Online_modes_need_the_explicit_meeting_link(string mode)
    {
        var fields = Fields(); fields["DeliveryMode"] = Typed("text", mode); Assert.Null(PentaBatchCreationFields.Read(Payload(fields)));
        fields["MeetingLink"] = Typed("text", "https://example.invalid/synthetic");
        Assert.Equal(mode, PentaBatchCreationFields.Read(Payload(fields))!.DeliveryMode);
    }

    [Theory]
    [InlineData("Capacity", 0)]
    [InlineData("Capacity", 1001)]
    [InlineData("WaitlistCapacity", -1)]
    [InlineData("SessionMinutes", 0)]
    [InlineData("SessionsPerWeek", 0)]
    public void Invalid_numeric_bounds_are_not_defaulted(string key, int value)
    {
        var fields = Fields(); fields[key] = Typed("integer", value); Assert.Null(PentaBatchCreationFields.Read(Payload(fields)));
    }

    [Theory]
    [InlineData("AcademyDesk.StudentOnboarding.Create", 1)]
    [InlineData(PentaTaskCatalog.BatchCreate, 2)]
    public void Other_tools_and_revisions_are_not_batch_commands(string tool, int revision) =>
        Assert.Null(PentaBatchCreationFields.Read(Payload(Fields(), tool, revision)));

    [Fact]
    public void Duplicate_json_keys_and_unresolved_dependency_values_are_rejected()
    {
        var payload = Payload(Fields()); Assert.Null(PentaBatchCreationFields.Read(payload.Replace("\"Name\":", "\"Name\":{\"kind\":\"text\",\"value\":\"Injected\"},\"Name\":")));
        var fields = Fields(); fields["CourseId"] = Typed("reference", "step:course"); Assert.Null(PentaBatchCreationFields.Read(Payload(fields)));
    }
}
