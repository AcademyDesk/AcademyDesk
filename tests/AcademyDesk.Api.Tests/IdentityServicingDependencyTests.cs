using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace AcademyDesk.Api.Tests;

public sealed class IdentityServicingDependencyTests
{
    [Fact]
    public void Loaded_identity_and_aspnet_assemblies_include_the_fixed_servicing_release()
    {
        // A clean package graph alone cannot prove which shared-framework assets ran.
        var assemblies = new[] { typeof(UserManager<>).Assembly,
            typeof(Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext).Assembly,
            typeof(DefaultHttpContext).Assembly };
        foreach (var assembly in assemblies)
        {
            var text = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0].Split('-')[0];
            Assert.True(Version.TryParse(text, out var version), "A loaded Identity/runtime component has no verifiable version.");
            Assert.Equal(10, version!.Major); Assert.Equal(0, version.Minor);
            Assert.True(version.Build >= 16, "Loaded Identity/runtime assemblies must include the 10.0.16 security fixes.");
        }
    }

    [Fact]
    public void Executing_runtime_includes_the_fixed_net10_servicing_release()
    {
        Assert.Equal(10, Environment.Version.Major); Assert.Equal(0, Environment.Version.Minor);
        Assert.True(Environment.Version.Build >= 16, "Do not qualify this release on the older globally installed runtime.");
    }
}
