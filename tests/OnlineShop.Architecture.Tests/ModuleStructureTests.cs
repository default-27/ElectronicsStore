using OnlineShop.Api.Platform;

namespace OnlineShop.Architecture.Tests;

public sealed class ModuleStructureTests
{
    public static TheoryData<string> Modules => new(Solution.Modules);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Every_module_has_all_layer_projects(string module)
    {
        foreach (var layer in Solution.Layers)
        {
            Assert.True(File.Exists(Solution.ProjectPath(module, layer)), $"Missing {module}.{layer} project.");
        }
    }

    [Fact]
    public void Host_composes_exactly_the_eleven_business_modules_with_their_own_schemas()
    {
        var registered = ModuleCatalog.All.ToDictionary(m => m.Name, m => m.Schema);

        Assert.Equal(Solution.Modules.Order(StringComparer.Ordinal), registered.Keys.Order(StringComparer.Ordinal));
        foreach (var (name, schema) in registered)
        {
            Assert.Equal(name.ToLowerInvariant(), schema);
        }
    }

    [Fact]
    public void There_is_no_admin_module() =>
        Assert.False(Directory.Exists(Path.Combine(Solution.BackendRoot, "Modules", "Admin")));
}
