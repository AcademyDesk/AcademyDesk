using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaTaskTeacherContractTests
{
    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Synthetic teacher gate";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    [Theory]
    [InlineData("Testing", null, true)]
    [InlineData("Development", null, false)]
    [InlineData("Production", null, false)]
    [InlineData("Testing", "Penta:Enabled", false)]
    [InlineData("Testing", "Penta:Tasks:Enabled", false)]
    [InlineData("Testing", "Penta:Tasks:BatchCreationEnabled", false)]
    [InlineData("Testing", "Penta:Tasks:ResultCoordinationEnabled", false)]
    [InlineData("Testing", "Penta:Tasks:TeacherCreationEnabled", false)]
    [InlineData("Testing", "absent", false)]
    public void Teacher_requires_every_host_gate_and_Testing_environment(string environment, string? disabled, bool expected)
    {
        var values = new Dictionary<string, string?> {
            ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true", ["Penta:Tasks:BatchCreationEnabled"] = "true",
            ["Penta:Tasks:ResultCoordinationEnabled"] = "true", ["Penta:Tasks:TeacherCreationEnabled"] = "true" };
        if (disabled == "absent") values.Remove("Penta:Tasks:TeacherCreationEnabled");
        else if (disabled is not null) values[disabled] = "false";
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Equal(expected, new PentaTaskRuntimeAccess(null!, null!, null!, config, new Host(environment)).TeacherCreationEnabled);
    }
    [Theory]
    [InlineData("teacherId")]
    [InlineData("tenantId")]
    [InlineData("receipt")]
    public void Preparation_never_accepts_browser_domain_or_authority_claims(string field)
    {
        var json = "{\"expectedVersion\":1,\"stepId\":\"teacher\",\"" + field + "\":\"untrusted\"}";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PentaTaskTeacherPreparation>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
    [Fact]
    public void Visible_version_and_step_identify_preparation_without_client_payload()
    {
        var input = JsonSerializer.Deserialize<PentaTaskTeacherPreparation>("{\"expectedVersion\":1,\"stepId\":\"teacher\"}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(1, input.ExpectedVersion); Assert.Equal("teacher", input.StepId); Assert.Null(input.PlanRevision);
    }

    [Fact]
    public void Batch_uses_only_a_verified_teacher_result_and_cannot_edit_saved_teacher()
    {
        var scope = new PentaOperationalScope("academy", "actor", "academydesk", "session", 1, 1);
        var today = new DateOnly(2026, 12, 19);
        var keys = new HashSet<string> { PentaTeacherCreationFields.Tool, PentaTaskCatalog.BatchCreate };
        object F(string kind, object value) => new { kind, value };
        var plan = PentaTaskPlanning.Create(scope, JsonSerializer.Serialize(new {
            contract = PentaTaskPlanning.Contract, base_revision = 0, steps = new object[] {
                new { id = "teacher", tool_key = PentaTeacherCreationFields.Tool, tool_revision = 1,
                    fields = new { FirstName = F("text", "Synthetic"), LastName = F("text", "Teacher") }, bindings = new { }, depends_on = Array.Empty<string>() },
                new { id = "batch", tool_key = PentaTaskCatalog.BatchCreate, tool_revision = 1,
                    fields = new { Name = F("text", "Synthetic group"), CourseId = F("reference", Guid.NewGuid().ToString("D")), Capacity = F("integer", 8) },
                    bindings = new { TeacherId = new { step_id = "teacher", output = "TeacherId" } }, depends_on = Array.Empty<string>() }
            }
        }), keys, today);
        var teacher = Guid.NewGuid();
        var result = new PentaTaskHostResult(scope, "teacher", PentaTeacherCreationFields.Tool, 1, "teacher-receipt", new Dictionary<string, Guid> { ["TeacherId"] = teacher });
        using var payload = JsonDocument.Parse(PentaTaskPlanning.PreparePayload(plan, "batch", [result], keys, today));
        Assert.Equal(teacher.ToString("D"), payload.RootElement.GetProperty("fields").GetProperty("TeacherId").GetProperty("value").GetString());
        Assert.Throws<ArgumentException>(() => PentaTaskPlanning.PreparePayload(plan, "teacher", [result], keys, today));
        Assert.Throws<ArgumentException>(() => PentaTaskPlanning.PreparePayload(plan, "batch", [result with { Identities = new Dictionary<string, Guid> { ["StudentId"] = teacher } }], keys, today));
    }
}
