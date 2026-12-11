using System.Text.Json;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaTaskEnrollmentContractTests
{
    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Synthetic enrollment gate";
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
    [InlineData("Testing", "Penta:Tasks:EnrollmentCreationEnabled", false)]
    [InlineData("Testing", "absent", false)]
    public void Enrollment_requires_every_host_gate_and_Testing_environment(string environment, string? disabled, bool expected)
    {
        var values = new Dictionary<string, string?> {
            ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true", ["Penta:Tasks:BatchCreationEnabled"] = "true",
            ["Penta:Tasks:ResultCoordinationEnabled"] = "true", ["Penta:Tasks:EnrollmentCreationEnabled"] = "true" };
        if (disabled == "absent") values.Remove("Penta:Tasks:EnrollmentCreationEnabled");
        else if (disabled is not null) values[disabled] = "false";
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Equal(expected, new PentaTaskRuntimeAccess(null!, null!, null!, config, new Host(environment)).EnrollmentCreationEnabled);
    }
    [Theory]
    [InlineData("studentId")]
    [InlineData("tenantId")]
    [InlineData("receipt")]
    public void Preparation_never_accepts_browser_domain_or_authority_claims(string field)
    {
        var json = "{\"expectedVersion\":1,\"stepId\":\"enroll\",\"" + field + "\":\"untrusted\"}";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PentaTaskEnrollmentPreparation>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
    [Fact]
    public void Visible_version_and_step_identify_preparation_without_client_payload()
    {
        var input = JsonSerializer.Deserialize<PentaTaskEnrollmentPreparation>("{\"expectedVersion\":1,\"stepId\":\"enroll\"}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(1, input.ExpectedVersion); Assert.Equal("enroll", input.StepId); Assert.Null(input.PlanRevision);
    }
}
