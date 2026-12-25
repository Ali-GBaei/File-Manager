using System.Reflection;
using CloudVault.Domain;

namespace CloudVault.Tests.Architecture;

public sealed class CleanArchitectureTests
{
    private static readonly Assembly DomainAssembly = typeof(DomainAssemblyReference).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_Should_Not_Reference_Other_Layers_Or_Infrastructure_Packages()
    {
        var referencedAssemblies = DomainAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .ToArray();

        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Application", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Api", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_Should_Not_Reference_Infrastructure_Or_Api()
    {
        var referencedAssemblies = ApplicationAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .ToArray();

        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Infrastructure_Should_Not_Reference_Api()
    {
        var referencedAssemblies = InfrastructureAssembly
            .GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .ToArray();

        Assert.DoesNotContain(referencedAssemblies, n => n!.StartsWith("CloudVault.Api", StringComparison.OrdinalIgnoreCase));
    }
}
