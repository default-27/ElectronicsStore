using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Application.Abstractions;

/// <summary>Read side of the Catalog (no tracking, no locks). Implemented with EF Core/PostgreSQL in Infrastructure.</summary>
public interface ICatalogQueries
{
    /// <summary>Every category (the taxonomy is small and bounded) with its subtree count of published products.</summary>
    Task<IReadOnlyList<CategoryRow>> GetCategoriesAsync(CancellationToken cancellationToken);

    Task<PagedResult<Brand>> ListBrandsAsync(bool includeArchived, PageRequest page, CancellationToken cancellationToken);

    Task<PagedResult<ProductSummaryRow>> SearchProductsAsync(ProductSearchCriteria criteria, PageRequest page, CancellationToken cancellationToken);

    Task<PagedResult<AdminProductRow>> ListAdminProductsAsync(AdminProductFilter filter, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Product with brand, category IDs, variants and non-deleted media.</summary>
    Task<ProductAggregate?> GetProductAsync(Guid productId, CancellationToken cancellationToken);

    Task<ProductAggregate?> GetProductBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<IReadOnlyList<PurchaseRow>> GetPurchaseRowsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken);
}

public sealed record CategoryRow(
    Guid Id,
    Guid? ParentCategoryId,
    string Name,
    string Slug,
    string? Description,
    int DisplayOrder,
    string Status,
    int PublishedProductCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public enum ProductSort
{
    Relevance = 1,
    Newest = 2,
    PriceAscending = 3,
    PriceDescending = 4,
    Name = 5,
}

/// <param name="CategoryIds">The selected category and its descendants; null for no category filter.</param>
/// <param name="SpecificationContainment">Canonical JSON the product specifications must contain; null for none.</param>
/// <param name="OptionContainment">Canonical JSON one ACTIVE variant's options must contain; null for none.</param>
public sealed record ProductSearchCriteria(
    string? Query,
    IReadOnlyCollection<Guid>? CategoryIds,
    Guid? BrandId,
    string? ProductTypeCode,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? SpecificationContainment,
    string? OptionContainment,
    ProductSort Sort);

public sealed record ProductSummaryRow(
    Guid ProductId,
    string Slug,
    string Name,
    Guid? BrandId,
    string? BrandName,
    string? BrandSlug,
    string ProductTypeCode,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyList<Guid> ActiveVariantIds,
    string? ImageStorageKey,
    string? ImageAltText,
    DateTimeOffset? PublishedAt);

public sealed record AdminProductFilter(string? Query, ProductStatus? Status);

public sealed record AdminProductRow(
    Guid ProductId,
    string Slug,
    string Name,
    string Status,
    string ProductTypeCode,
    string? BrandName,
    int VariantCount,
    int ActiveVariantCount,
    DateTimeOffset UpdatedAt);

public sealed record ProductAggregate(
    Product Product,
    Brand? Brand,
    IReadOnlyList<Guid> CategoryIds,
    IReadOnlyList<ProductVariant> Variants,
    IReadOnlyList<ProductMedia> Media);

public sealed record PurchaseRow(Product Product, ProductVariant Variant, string? BrandName, IReadOnlyList<Guid> CategoryIds);
