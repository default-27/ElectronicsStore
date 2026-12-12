using System.ComponentModel.DataAnnotations;

namespace OnlineShop.Modules.Catalog.Application;

/// <summary>Non-secret Catalog settings (section "Catalog").</summary>
public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    [Required]
    public MediaOptions Media { get; set; } = new();

    public DemoSeedOptions DemoSeed { get; set; } = new();
}

public sealed class MediaOptions
{
    /// <summary>Allowlisted image MIME types (configured in appsettings.json; an empty list fails startup).</summary>
    [Required]
    [MinLength(1)]
    public IList<string> AllowedMimeTypes { get; init; } = [];

    [Range(1, 104_857_600)]
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed class DemoSeedOptions
{
    /// <summary>Development only: seed the demo catalog on startup (idempotent by slug).</summary>
    public bool Enabled { get; set; }
}
