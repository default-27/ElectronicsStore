using System.Text.Json;
using OnlineShop.Modules.Catalog.Application.Common;

namespace OnlineShop.Modules.Catalog.Application.Browse;

public sealed record CategoryNode(
    Guid CategoryId,
    string Name,
    string Slug,
    string? Description,
    int ProductCount,
    IReadOnlyList<CategoryNode> Children);

/// <summary>Listing image: the shared primary image, else the first shared, else the first variant image.</summary>
public sealed record ThumbnailView(string Url, string? AltText);

public sealed record ProductSummaryView(
    Guid ProductId,
    string Slug,
    string Name,
    BrandRef? Brand,
    string ProductTypeCode,
    decimal? MinPrice,
    decimal? MaxPrice,
    string Currency,
    int VariantCount,
    ThumbnailView? Image,
    string Availability,
    DateTimeOffset? PublishedAt);

/// <param name="Category">The category filter, when one was applied.</param>
/// <param name="CategoryPath">Root-first path of <paramref name="Category"/> (breadcrumb).</param>
public sealed record ProductSearchView(
    IReadOnlyList<ProductSummaryView> Items,
    int Page,
    int PageSize,
    int TotalCount,
    string Sort,
    CategoryRef? Category,
    IReadOnlyList<CategoryRef> CategoryPath,
    IReadOnlyList<CategoryRef> Subcategories,
    BrandRef? Brand);

public sealed record ProductDetailView(
    Guid ProductId,
    string Slug,
    string Name,
    string? Description,
    string? ModelName,
    string? ModelNumber,
    BrandRef? Brand,
    string ProductTypeCode,
    string ProductTypeName,
    JsonElement Specifications,
    IReadOnlyList<AttributeView> SpecificationLabels,
    IReadOnlyList<AttributeView> OptionLabels,
    IReadOnlyList<CategoryRef> Categories,
    IReadOnlyList<CategoryRef> Breadcrumb,
    IReadOnlyList<VariantView> Variants,
    IReadOnlyList<ImageView> Images,
    DateTimeOffset? PublishedAt);

/// <summary>Raw query-string search input; validated by <see cref="CatalogBrowseService.SearchAsync"/>.</summary>
public sealed record ProductSearchInput(
    string? Query,
    string? CategorySlug,
    string? BrandSlug,
    string? ProductTypeCode,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyDictionary<string, string>? SpecificationFilters,
    IReadOnlyDictionary<string, string>? OptionFilters,
    string? Sort);
