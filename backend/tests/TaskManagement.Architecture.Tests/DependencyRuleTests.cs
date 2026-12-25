using System.Reflection;

namespace TaskManagement.Architecture.Tests;

/// <summary>
/// The dependency rule: references point inward only (Api -> Application -> Domain; Infrastructure -> Application, Domain;
/// Api -> Infrastructure only to compose the application in Program.cs). Checked twice: on the project files (what a
/// project may reference) and on the compiled assemblies (what the code really uses).
/// </summary>
public class DependencyRuleTests
{
    // What the endpoints and API helpers must reach only through a use case, by assembly-name prefix.
    private static readonly string[] PersistenceAndIdentity =
    [
        "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore.Identity", "Microsoft.Extensions.Identity", "Npgsql",
        "Microsoft.IdentityModel.JsonWebTokens",
    ];

    // ---- Domain ----

    [Fact]
    public void Domain_project_references_no_project_and_no_package()
    {
        Assert.Empty(Layers.ProjectReferences(Layers.DomainName));
        Assert.Empty(Layers.PackageReferences(Layers.DomainName));
    }

    [Fact]
    public void Domain_assembly_uses_nothing_but_the_runtime()
    {
        var offending = Layers.ReferencedAssemblies(Layers.Domain)
            .Where(name => name.StartsWith("TaskManagement.", StringComparison.Ordinal) || name.StartsWith("Microsoft.", StringComparison.Ordinal) || name.StartsWith("Npgsql", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(offending);
    }

    // ---- Application ----

    [Fact]
    public void Application_project_references_only_the_domain()
    {
        Assert.Equal([Layers.DomainName], Layers.ProjectReferences(Layers.ApplicationName));
    }

    [Fact]
    public void Application_project_uses_only_the_allowed_packages()
    {
        // EF Core (not a provider) for DbSet and the async query operators in the IAppDbContext port; DI and logging abstractions.
        string[] allowed =
        [
            "Microsoft.EntityFrameworkCore",
            "Microsoft.Extensions.DependencyInjection.Abstractions",
            "Microsoft.Extensions.Logging.Abstractions",
        ];

        Assert.All(Layers.PackageReferences(Layers.ApplicationName), package => Assert.Contains(package, allowed));
    }

    [Fact]
    public void Application_assembly_uses_only_the_domain_and_no_web_provider_or_identity_code()
    {
        var references = Layers.ReferencedAssemblies(Layers.Application);

        Assert.Contains(Layers.DomainName, references);
        Assert.DoesNotContain(Layers.InfrastructureName, references);
        Assert.DoesNotContain(Layers.ApiName, references);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Npgsql", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.EntityFrameworkCore.Relational", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.Extensions.Identity", StringComparison.Ordinal));
        Assert.DoesNotContain(references, name => name.Contains("IdentityModel", StringComparison.Ordinal));
    }

    // ---- Infrastructure ----

    [Fact]
    public void Infrastructure_project_references_application_and_domain_but_never_the_api()
    {
        Assert.Equal([Layers.ApplicationName, Layers.DomainName], Layers.ProjectReferences(Layers.InfrastructureName));
        Assert.DoesNotContain(Layers.ApiName, Layers.ReferencedAssemblies(Layers.Infrastructure));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_asp_net_core_hosting()
    {
        // Identity's EF stores live in Microsoft.AspNetCore.Identity.EntityFrameworkCore; nothing else from ASP.NET Core is used.
        var offending = Layers.ReferencedAssemblies(Layers.Infrastructure)
            .Where(name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) && name != "Microsoft.AspNetCore.Identity.EntityFrameworkCore")
            .ToArray();

        Assert.Empty(offending);
    }

    // ---- Api ----

    [Fact]
    public void Api_project_references_the_three_inner_projects()
    {
        Assert.Equal([Layers.ApplicationName, Layers.DomainName, Layers.InfrastructureName], Layers.ProjectReferences(Layers.ApiName));
    }

    [Theory]
    [InlineData("TaskManagement.Api.Endpoints")]
    [InlineData("TaskManagement.Api.Common")]
    public void Api_endpoints_and_helpers_never_use_infrastructure_types(string ns)
    {
        var types = TypeUsage.TypesIn(Layers.Api, ns).ToList();
        Assert.NotEmpty(types);

        var offending = types
            .SelectMany(type => TypeUsage.UsedBy(type)
                .Where(used => used.Assembly == Layers.Infrastructure)
                .Select(used => $"{type.FullName} uses {used.FullName}"))
            .Distinct()
            .ToList();

        Assert.Empty(offending);
    }

    [Theory]
    [InlineData("TaskManagement.Api.Endpoints")]
    [InlineData("TaskManagement.Api.Common")]
    public void Api_endpoints_and_helpers_never_touch_ef_core_or_identity_directly(string ns)
    {
        var offending = TypeUsage.TypesIn(Layers.Api, ns)
            .SelectMany(type => TypeUsage.UsedBy(type)
                .Where(used => used.Assembly.GetName().Name is { } name
                    && PersistenceAndIdentity.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
                .Select(used => $"{type.FullName} uses {used.FullName}"))
            .Distinct()
            .ToList();

        Assert.Empty(offending);
    }

    [Fact]
    public void The_type_scanner_sees_dependencies_inside_method_bodies()
    {
        // Guards the guard: AuthEndpoints only reaches the Login use case inside a compiler-generated async state machine.
        var used = TypeUsage.TypesIn(Layers.Api, "TaskManagement.Api.Endpoints")
            .SelectMany(TypeUsage.UsedBy)
            .ToHashSet();

        Assert.Contains(typeof(TaskManagement.Application.Auth.Login), used);
        Assert.Contains(typeof(TaskManagement.Application.Common.Result<TaskManagement.Application.Auth.LoginResponse>), used);
    }

    [Fact]
    public void The_type_scanner_does_report_infrastructure_use_where_it_is_allowed()
    {
        // The composition root may use Infrastructure (JwtAuthentication reads JwtOptions); the scanner must see that,
        // or the Endpoints/Common checks above would pass vacuously.
        var used = TypeUsage.TypesIn(Layers.Api, "TaskManagement.Api.Composition")
            .SelectMany(TypeUsage.UsedBy)
            .Where(t => t.Assembly == Layers.Infrastructure)
            .ToList();

        Assert.Contains(typeof(TaskManagement.Infrastructure.Identity.JwtOptions), used);
    }

    [Fact]
    public void Use_cases_never_see_http()
    {
        var offending = Layers.Application.GetTypes()
            .SelectMany(type => TypeUsage.UsedBy(type)
                .Where(used => used.Assembly.GetName().Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
                .Select(used => $"{type.FullName} uses {used.FullName}"))
            .ToList();

        Assert.Empty(offending);
    }

    [Fact]
    public void Every_use_case_is_registered_by_AddApplication()
    {
        var useCases = Layers.Application.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsPublic: true }
                && t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Any(m => m.Name is "ExecuteAsync" or "Execute"))
            .ToList();
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        TaskManagement.Application.DependencyInjection.AddApplication(services);

        Assert.NotEmpty(useCases);
        Assert.All(useCases, useCase => Assert.Contains(services, d => d.ServiceType == useCase));
    }
}
