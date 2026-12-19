using System.Reflection;
using AcademyDesk.Api.Controllers;
using AcademyDesk.Api.Intelligence.Penta;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AcademyDesk.Api.Tests;

public sealed class PentaTaskEnrollmentLifecycleContractTests
{
    private sealed class Host(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Synthetic lifecycle gate";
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
    [InlineData("Testing", "Penta:Tasks:EnrollmentLifecycleEnabled", false)]
    [InlineData("Testing", "absent", false)]
    public void Lifecycle_requires_explicit_host_gates_in_Testing(string environment, string? disabled, bool expected)
    {
        var values = new Dictionary<string, string?> {
            ["Penta:Enabled"] = "true", ["Penta:Tasks:Enabled"] = "true", ["Penta:Tasks:BatchCreationEnabled"] = "true",
            ["Penta:Tasks:ResultCoordinationEnabled"] = "true", ["Penta:Tasks:EnrollmentLifecycleEnabled"] = "true" };
        if (disabled == "absent") values.Remove("Penta:Tasks:EnrollmentLifecycleEnabled");
        else if (disabled is not null) values[disabled] = "false";
        Assert.Equal(expected, new PentaTaskRuntimeAccess(null!, null!, null!,
            new ConfigurationBuilder().AddInMemoryCollection(values).Build(), new Host(environment)).EnrollmentLifecycleEnabled);
    }
    [Fact]
    public void Every_update_and_transfer_endpoint_requires_real_Identity_bearer()
    {
        var methods = typeof(PentaChatController).GetMethods().Where(x => x.Name.EndsWith("TaskEnrollmentUpdate") || x.Name.EndsWith("TaskEnrollmentTransfer")).ToArray();
        Assert.Equal(10, methods.Length);
        foreach (var method in methods)
        {
            Assert.Contains(method.GetCustomAttributes<AuthorizeAttribute>(), x => x.AuthenticationSchemes == "Identity.Bearer");
            var route = Assert.Single(method.GetCustomAttributes<HttpMethodAttribute>());
            Assert.Contains("tasks/conversations/{conversationId:guid}/enrollment-", route.Template);
            Assert.Contains("/{requestId:guid}", route.Template);
            Assert.Equal(method.Name.StartsWith("Read") ? "GET" : "POST", Assert.Single(route.HttpMethods));
        }
    }
}
