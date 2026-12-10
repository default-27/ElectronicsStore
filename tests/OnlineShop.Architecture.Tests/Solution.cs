using System.Xml.Linq;

namespace OnlineShop.Architecture.Tests;

/// <summary>Reads backend project files so dependency rules are checked on declared references.</summary>
internal static class Solution
{
    public static readonly string[] Modules =
    [
        "Accounts", "Catalog", "Inventory", "Cart", "Checkout", "Orders",
        "Payments", "Promotions", "Rewards", "Reviews", "Notifications",
    ];

    public static readonly string[] Layers = ["Domain", "Application", "Contracts", "Presentation", "Infrastructure"];

    public static string BackendRoot { get; } = Path.Combine(FindRepositoryRoot(), "src", "backend");

    public static string ProjectPath(string module, string layer)
    {
        var name = $"OnlineShop.Modules.{module}.{layer}";
        return Path.Combine(BackendRoot, "Modules", module, name, name + ".csproj");
    }

    public static IReadOnlyList<string> ProjectReferences(string projectPath) =>
        Items(projectPath, "ProjectReference")
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', Path.DirectorySeparatorChar)))
            .ToArray();

    public static IReadOnlyList<string> Items(string projectPath, string itemType) =>
        XDocument.Load(projectPath)
            .Descendants(itemType)
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .ToArray();

    public static IEnumerable<string> AllBackendProjects() =>
        Directory.EnumerateFiles(BackendRoot, "*.csproj", SearchOption.AllDirectories);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
