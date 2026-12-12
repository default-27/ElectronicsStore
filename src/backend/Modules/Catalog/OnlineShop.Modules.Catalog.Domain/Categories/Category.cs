using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.Categories;

public enum CategoryStatus
{
    Active = 1,

    /// <summary>Kept out of storefront navigation; products remain browsable.</summary>
    Hidden = 2,

    Archived = 3,
}

public static class CategoryStatusCodes
{
    public const string Active = "ACTIVE";
    public const string Hidden = "HIDDEN";
    public const string Archived = "ARCHIVED";

    public static string ToCode(CategoryStatus status) => status switch
    {
        CategoryStatus.Active => Active,
        CategoryStatus.Hidden => Hidden,
        CategoryStatus.Archived => Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static CategoryStatus FromCode(string code) => code switch
    {
        Active => CategoryStatus.Active,
        Hidden => CategoryStatus.Hidden,
        Archived => CategoryStatus.Archived,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown category status."),
    };

    public static bool TryFromCode(string? code, out CategoryStatus status)
    {
        switch (code?.Trim().ToUpperInvariant())
        {
            case Active: status = CategoryStatus.Active; return true;
            case Hidden: status = CategoryStatus.Hidden; return true;
            case Archived: status = CategoryStatus.Archived; return true;
            default: status = default; return false;
        }
    }
}

/// <summary>
/// A node of the merchandising taxonomy. The hierarchy is acyclic; the use case checks cycles
/// against the stored tree while holding the hierarchy lock, because that is a cross-row rule.
/// </summary>
public sealed class Category
{
    public const int NameMaxLength = 120;
    public const int SlugMaxLength = 140;
    public const int DescriptionMaxLength = 4000;

    private Category()
    {
        Name = string.Empty;
        Slug = string.Empty;
    }

    public Guid Id { get; private set; }

    public Guid? ParentCategoryId { get; private set; }

    public string Name { get; private set; }

    public string Slug { get; private set; }

    public string? Description { get; private set; }

    public int DisplayOrder { get; private set; }

    public CategoryStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Category Create(
        Guid id, Guid? parentCategoryId, string? name, string? slug, string? description, int displayOrder, DateTimeOffset now)
    {
        var category = new Category { Id = id, Status = CategoryStatus.Active, CreatedAt = now };
        category.Update(name, slug, description, displayOrder, now);
        category.MoveTo(parentCategoryId, now);
        return category;
    }

    public void Update(string? name, string? slug, string? description, int displayOrder, DateTimeOffset now)
    {
        Name = Text.Required(name, NameMaxLength, "name", "Category name");
        Slug = Text.Slug(slug, Name, SlugMaxLength);
        Description = Text.Optional(description, DescriptionMaxLength, "description", "Description");
        if (displayOrder < 0)
        {
            throw new DomainException("display_order_invalid", "Display order must be zero or greater.", field: "displayOrder");
        }

        DisplayOrder = displayOrder;
        UpdatedAt = now;
    }

    /// <summary>Changes the parent. Self-parenting is rejected here; deeper cycles are rejected by the use case.</summary>
    public void MoveTo(Guid? parentCategoryId, DateTimeOffset now)
    {
        if (parentCategoryId == Id)
        {
            throw new DomainException("category_cycle", "A category cannot be its own parent.", field: "parentCategoryId");
        }

        ParentCategoryId = parentCategoryId;
        UpdatedAt = now;
    }

    public void SetStatus(CategoryStatus status, DateTimeOffset now)
    {
        Status = status;
        UpdatedAt = now;
    }
}
