using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.Brands;

public enum BrandStatus
{
    Active = 1,
    Archived = 2,
}

public static class BrandStatusCodes
{
    public const string Active = "ACTIVE";
    public const string Archived = "ARCHIVED";

    public static string ToCode(BrandStatus status) => status switch
    {
        BrandStatus.Active => Active,
        BrandStatus.Archived => Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static BrandStatus FromCode(string code) => code switch
    {
        Active => BrandStatus.Active,
        Archived => BrandStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown brand status."),
    };
}

/// <summary>
/// A normalized brand. Referenced brands are archived, never hard-deleted; only ACTIVE brands may be
/// assigned to products (checked by the use case under a brand row lock).
/// </summary>
public sealed class Brand
{
    public const int NameMaxLength = 120;
    public const int SlugMaxLength = 140;

    private Brand()
    {
        Name = string.Empty;
        NameNormalized = string.Empty;
        Slug = string.Empty;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    /// <summary>Trimmed, lower-case name; unique so "Voltix" and " voltix " cannot both exist.</summary>
    public string NameNormalized { get; private set; }

    public string Slug { get; private set; }

    public BrandStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public bool IsActive => Status == BrandStatus.Active;

    public static Brand Create(Guid id, string? name, string? slug, DateTimeOffset now)
    {
        var brand = new Brand { Id = id, Status = BrandStatus.Active, CreatedAt = now };
        brand.Update(name, slug, now);
        return brand;
    }

    public void Update(string? name, string? slug, DateTimeOffset now)
    {
        Name = Text.Required(name, NameMaxLength, "name", "Brand name");
        NameNormalized = Normalize(Name);
        Slug = Text.Slug(slug, Name, SlugMaxLength);
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now)
    {
        if (Status == BrandStatus.Archived)
        {
            return;
        }

        Status = BrandStatus.Archived;
        ArchivedAt = now;
        UpdatedAt = now;
    }

    public void Restore(DateTimeOffset now)
    {
        if (Status == BrandStatus.Active)
        {
            return;
        }

        Status = BrandStatus.Active;
        ArchivedAt = null;
        UpdatedAt = now;
    }

    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
#pragma warning disable CA1308 // The normalized form is defined as lower-case.
        return name.Trim().ToLowerInvariant();
#pragma warning restore CA1308
    }
}
