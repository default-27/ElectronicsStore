namespace OnlineShop.Architecture.Tests;

public sealed class DependencyRuleTests
{
    public static TheoryData<string> Modules => new(Solution.Modules);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_on_nothing(string module)
    {
        var project = Solution.ProjectPath(module, "Domain");

        Assert.Empty(Solution.ProjectReferences(project));
        Assert.Empty(Solution.Items(project, "PackageReference"));
        Assert.Empty(Solution.Items(project, "FrameworkReference"));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_depend_on_nothing(string module)
    {
        var project = Solution.ProjectPath(module, "Contracts");

        Assert.Empty(Solution.ProjectReferences(project));
        Assert.Empty(Solution.Items(project, "FrameworkReference"));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_depends_only_on_its_domain_and_on_contracts(string module)
    {
        var references = Solution.ProjectReferences(Solution.ProjectPath(module, "Application"));
        Assert.Contains($"OnlineShop.Modules.{module}.Domain", references);

        foreach (var reference in references)
        {
            Assert.True(
                reference == $"OnlineShop.Modules.{module}.Domain" || reference.EndsWith(".Contracts", StringComparison.Ordinal),
                $"{module}.Application must not reference {reference}.");
        }
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Presentation_does_not_depend_on_infrastructure(string module)
    {
        Assert.DoesNotContain(
            Solution.ProjectReferences(Solution.ProjectPath(module, "Presentation")),
            reference => reference.EndsWith(".Infrastructure", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Modules_reference_other_modules_only_through_contracts(string module)
    {
        foreach (var layer in Solution.Layers)
        {
            foreach (var reference in Solution.ProjectReferences(Solution.ProjectPath(module, layer)))
            {
                var isOtherModule = reference.StartsWith("OnlineShop.Modules.", StringComparison.Ordinal)
                    && !reference.StartsWith($"OnlineShop.Modules.{module}.", StringComparison.Ordinal);

                Assert.False(
                    isOtherModule && !reference.EndsWith(".Contracts", StringComparison.Ordinal),
                    $"{module}.{layer} references {reference}; only another module's Contracts are allowed.");
            }
        }
    }

    [Fact]
    public void No_project_uses_excluded_packages()
    {
        string[] excluded = ["Microsoft.AspNetCore.Identity", "MediatR", "Quartz", "MassTransit.RabbitMQ"];

        foreach (var project in Solution.AllBackendProjects())
        {
            foreach (var package in Solution.Items(project, "PackageReference"))
            {
                Assert.DoesNotContain(excluded, prefix => package.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
