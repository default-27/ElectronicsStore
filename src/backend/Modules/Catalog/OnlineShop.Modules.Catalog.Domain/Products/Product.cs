using OnlineShop.Modules.Catalog.Domain.Common;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Domain.Products;

/// <summary>Validated descriptive fields of a product.</summary>
public sealed record ProductDetails
{
    public const int NameMaxLength = 200;
    public const int SlugMaxLength = 220;
    public const int DescriptionMaxLength = 20000;
    public const int ModelMaxLength = 120;

    private ProductDetails(string name, string slug, string? description, string? modelName, string? modelNumber)
    {
        Name = name;
        Slug = slug;
        Description = description;
        ModelName = modelName;
        ModelNumber = modelNumber;
    }

    public string Name { get; }

    public string Slug { get; }

    public string? Description { get; }

    public string? ModelName { get; }

    public string? ModelNumber { get; }

    public static ProductDetails Create(string? name, string? slug, string? description, string? modelName, string? modelNumber)
    {
        var validName = Text.Required(name, NameMaxLength, "name", "Product name");
        return new ProductDetails(
            validName,
            Text.Slug(slug, validName, SlugMaxLength),
            Text.Optional(description, DescriptionMaxLength, "description", "Description"),
            Text.Optional(modelName, ModelMaxLength, "modelName", "Model name"),
            Text.Optional(modelNumber, ModelMaxLength, "modelNumber", "Model number"));
    }
}

/// <summary>
/// The customer-facing product page/family. Purchasable configurations are its <see cref="ProductVariant"/>s.
/// Lifecycle: DRAFT → PUBLISHED ⇄ ARCHIVED, DRAFT → ARCHIVED. Publishing needs at least one ACTIVE variant;
/// that cross-row rule is checked by the publishing use case under the product row lock.
/// </summary>
public sealed class Product
{
    private Product()
    {
        ProductTypeCode = string.Empty;
        Name = string.Empty;
        Slug = string.Empty;
        Specifications = AttributeDocument.Empty;
    }

    public Guid Id { get; private set; }

    public Guid? BrandId { get; private set; }

    /// <summary>Code from <see cref="ProductTypeRegistry"/>; fixed after creation because it governs the JSON documents.</summary>
    public string ProductTypeCode { get; private set; }

    public string Name { get; private set; }

    public string Slug { get; private set; }

    public string? Description { get; private set; }

    public string? ModelName { get; private set; }

    public string? ModelNumber { get; private set; }

    /// <summary>Canonical JSON object validated against the ProductType specification keys.</summary>
    public string Specifications { get; private set; }

    public ProductStatus Status { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsPublished => Status == ProductStatus.Published;

    public ProductTypeDefinition ProductType => ProductTypeRegistry.Get(ProductTypeCode);

    public static Product CreateDraft(
        Guid id, ProductTypeDefinition productType, Guid? brandId, ProductDetails details, string canonicalSpecifications, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(productType);
        var product = new Product
        {
            Id = id,
            ProductTypeCode = productType.Code,
            Status = ProductStatus.Draft,
            CreatedAt = now,
        };
        product.Update(brandId, details, canonicalSpecifications, now);
        return product;
    }

    public void Update(Guid? brandId, ProductDetails details, string canonicalSpecifications, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalSpecifications);
        BrandId = brandId;
        Name = details.Name;
        Slug = details.Slug;
        Description = details.Description;
        ModelName = details.ModelName;
        ModelNumber = details.ModelNumber;
        Specifications = canonicalSpecifications;
        UpdatedAt = now;
    }

    /// <param name="hasActiveVariant">Whether an ACTIVE variant exists, read under this product's row lock.</param>
    public void Publish(bool hasActiveVariant, DateTimeOffset now)
    {
        if (Status == ProductStatus.Published)
        {
            return;
        }

        if (!hasActiveVariant)
        {
            throw new DomainException(
                "product_requires_active_variant",
                "A product needs at least one active variant before it can be published.",
                DomainErrorKind.Conflict);
        }

        Status = ProductStatus.Published;
        PublishedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Soft deactivation: blocks future checkout; history and payment-protected purchases are unaffected.</summary>
    public void Archive(DateTimeOffset now)
    {
        if (Status == ProductStatus.Archived)
        {
            return;
        }

        Status = ProductStatus.Archived;
        UpdatedAt = now;
    }
}

/// <summary>Membership of a product in a category. There is no primary category.</summary>
public sealed class ProductCategory
{
    private ProductCategory()
    {
    }

    public ProductCategory(Guid productId, Guid categoryId, DateTimeOffset createdAt)
    {
        ProductId = productId;
        CategoryId = categoryId;
        CreatedAt = createdAt;
    }

    public Guid ProductId { get; private set; }

    public Guid CategoryId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
