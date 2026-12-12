using System.Text.Json;
using System.Text.Json.Nodes;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Common;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Application.Browse;

/// <summary>
/// Public, anonymous catalog reads (FR-CAT-001..013): category tree, brands, product types, search/filter/sort and
/// product details. Only PUBLISHED products, ACTIVE variants and ACTIVE images are visible.
/// </summary>
public sealed class CatalogBrowseService(
    ICatalogQueries queries,
    IBrandRepository brands,
    IVariantAvailabilityReader availability,
    IProductMediaStorage storage)
{
    public const string SortRelevance = "relevance";
    public const string SortNewest = "newest";
    public const string SortPriceAscending = "price_asc";
    public const string SortPriceDescending = "price_desc";
    public const string SortName = "name";

    /// <summary>FR-CAT-007: navigable tree (a category and all its ancestors ACTIVE), ordered by display order.</summary>
    public async Task<IReadOnlyList<CategoryNode>> GetCategoryTreeAsync(CancellationToken cancellationToken)
    {
        var tree = new CategoryTree(await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false));
        IReadOnlyList<CategoryNode> Build(Guid? parentId) =>
            tree.ChildrenOf(parentId)
                .Where(c => c.Status == Domain.Categories.CategoryStatusCodes.Active)
                .Select(c => new CategoryNode(c.Id, c.Name, c.Slug, c.Description, c.PublishedProductCount, Build(c.Id)))
                .ToList();
        return Build(null);
    }

    public async Task<PagedResult<BrandRef>> ListBrandsAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var result = await queries.ListBrandsAsync(includeArchived: false, page, cancellationToken).ConfigureAwait(false);
        return new PagedResult<BrandRef>(
            result.Items.Select(b => new BrandRef(b.Id, b.Name, b.Slug)).ToList(), result.Page, result.PageSize, result.TotalCount);
    }

    public static IReadOnlyList<ProductTypeView> GetProductTypes() => ProductTypeRegistry.All.Select(ProductTypeView.From).ToList();

    /// <summary>FR-CAT-010/011/012: search, attribute filters, sort and pagination.</summary>
    public async Task<Result<ProductSearchView>> SearchAsync(ProductSearchInput input, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(page);
        var query = string.IsNullOrWhiteSpace(input.Query) ? null : input.Query.Trim();
        if (query?.Length > 200)
        {
            return new UseCaseError("query_too_long", "Search text must be at most 200 characters.", ErrorKind.Validation, "q");
        }

        if (!TryParseSort(input.Sort, query is not null, out var sort, out var sortCode))
        {
            return CatalogErrors.SortInvalid;
        }

        if (input.MinPrice < 0 || input.MaxPrice < 0)
        {
            return CatalogErrors.PriceRangeInvalid with { Message = "Prices cannot be negative." };
        }

        if (input.MinPrice > input.MaxPrice)
        {
            return CatalogErrors.PriceRangeInvalid;
        }

        // Category (with descendants) and brand.
        var tree = new CategoryTree(await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false));
        CategoryRow? category = null;
        if (!string.IsNullOrWhiteSpace(input.CategorySlug))
        {
            category = tree.FindBySlug(input.CategorySlug);
            if (category is null || !tree.IsBrowsable(category.Id))
            {
                return CatalogErrors.CategoryNotFound;
            }
        }

        BrandRef? brand = null;
        if (!string.IsNullOrWhiteSpace(input.BrandSlug))
        {
            var found = await brands.GetBySlugAsync(input.BrandSlug.Trim(), cancellationToken).ConfigureAwait(false);
            if (found is null)
            {
                return CatalogErrors.BrandNotFound;
            }

            brand = new BrandRef(found.Id, found.Name, found.Slug);
        }

        // Attribute filters are validated against the ProductType and combined into containment documents.
        ProductTypeDefinition? productType = null;
        if (!string.IsNullOrWhiteSpace(input.ProductTypeCode))
        {
            productType = ProductTypeRegistry.Find(input.ProductTypeCode);
            if (productType is null)
            {
                return new UseCaseError("product_type_unknown", "Unknown product type.", ErrorKind.Validation, "type");
            }
        }

        string? specificationContainment;
        string? optionContainment;
        try
        {
            specificationContainment = Containment(productType, input.SpecificationFilters, options: false);
            optionContainment = Containment(productType, input.OptionFilters, options: true);
        }
        catch (DomainException exception)
        {
            return CatalogErrors.FromDomain(exception);
        }
        catch (FilterWithoutTypeException)
        {
            return CatalogErrors.FilterInvalid;
        }

        var criteria = new ProductSearchCriteria(
            query,
            category is null ? null : tree.SelfAndDescendants(category.Id),
            brand?.BrandId,
            productType?.Code,
            input.MinPrice,
            input.MaxPrice,
            specificationContainment,
            optionContainment,
            sort);
        var result = await queries.SearchProductsAsync(criteria, page, cancellationToken).ConfigureAwait(false);

        var variantIds = result.Items.SelectMany(p => p.ActiveVariantIds).Distinct().ToList();
        var stock = await availability.GetAsync(variantIds, cancellationToken).ConfigureAwait(false);
        var items = result.Items.Select(row => new ProductSummaryView(
            row.ProductId,
            row.Slug,
            row.Name,
            row.BrandId is { } brandId ? new BrandRef(brandId, row.BrandName!, row.BrandSlug!) : null,
            row.ProductTypeCode,
            row.MinPrice,
            row.MaxPrice,
            Currency.Usd,
            row.ActiveVariantIds.Count,
            row.ImageStorageKey is { } key ? new ThumbnailView(storage.GetPublicUrl(key), row.ImageAltText) : null,
            Summarize(row.ActiveVariantIds, stock),
            row.PublishedAt)).ToList();

        var path = category is null ? [] : tree.PathTo(category.Id).Select(ToRef).ToList();
        var subcategories = category is null
            ? []
            : tree.ChildrenOf(category.Id).Where(c => c.Status == Domain.Categories.CategoryStatusCodes.Active).Select(ToRef).ToList();
        return new ProductSearchView(
            items, result.Page, result.PageSize, result.TotalCount, sortCode, category is null ? null : ToRef(category), path, subcategories, brand);
    }

    /// <summary>
    /// FR-CAT-002/003/004/005/013: product page. <paramref name="viaCategorySlug"/> is the category the customer
    /// navigated through; it becomes the breadcrumb when the product belongs to it or one of its descendants.
    /// </summary>
    public async Task<Result<ProductDetailView>> GetProductAsync(string slug, string? viaCategorySlug, CancellationToken cancellationToken)
    {
        var aggregate = await queries.GetProductBySlugAsync(slug?.Trim() ?? string.Empty, cancellationToken).ConfigureAwait(false);
        if (aggregate is null || !aggregate.Product.IsPublished)
        {
            return CatalogErrors.ProductNotFound;
        }

        var product = aggregate.Product;
        var productType = product.ProductType;
        var tree = new CategoryTree(await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false));
        var categories = aggregate.CategoryIds
            .Select(tree.Find)
            .OfType<CategoryRow>()
            .Where(c => tree.IsBrowsable(c.Id))
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(ToRef)
            .ToList();

        IReadOnlyList<CategoryRef> breadcrumb = [];
        if (tree.FindBySlug(viaCategorySlug) is { } via && tree.IsBrowsable(via.Id))
        {
            var subtree = tree.SelfAndDescendants(via.Id);
            if (aggregate.CategoryIds.Any(subtree.Contains))
            {
                breadcrumb = tree.PathTo(via.Id).Select(ToRef).ToList();
            }
        }

        var activeVariants = aggregate.Variants.Where(v => v.IsActive).OrderBy(v => v.Price).ThenBy(v => v.CreatedAt).ToList();
        var activeMedia = aggregate.Media.Where(m => m.IsActive).ToList();
        var sharedImages = Gallery(activeMedia.Where(m => m.VariantId is null));
        var stock = await availability.GetAsync(activeVariants.Select(v => v.Id).ToList(), cancellationToken).ConfigureAwait(false);

        var variants = activeVariants.Select(variant =>
        {
            var own = Gallery(activeMedia.Where(m => m.VariantId == variant.Id));
            var state = stock.GetValueOrDefault(variant.Id) ?? VariantAvailability.Unknown;
            return new VariantView(
                variant.Id,
                variant.Sku,
                variant.DisplayName,
                JsonText.Parse(variant.OptionValues),
                variant.Price,
                Currency.Usd,
                variant.MaxPerCheckoutQuantity,
                VariantStatusCodes.ToCode(variant.Status),
                IsPurchasable: state.Status != VariantAvailability.OutOfStockStatus,
                new AvailabilityView(state.Status, state.AvailableQuantity),
                own.Count > 0 ? own : sharedImages);
        }).ToList();

        return new ProductDetailView(
            product.Id,
            product.Slug,
            product.Name,
            product.Description,
            product.ModelName,
            product.ModelNumber,
            aggregate.Brand is { } brand ? new BrandRef(brand.Id, brand.Name, brand.Slug) : null,
            productType.Code,
            productType.DisplayName,
            JsonText.Parse(product.Specifications),
            productType.Specifications.Select(AttributeView.From).ToList(),
            productType.Options.Select(AttributeView.From).ToList(),
            categories,
            breadcrumb,
            variants,
            sharedImages,
            product.PublishedAt);
    }

    /// <summary>Primary first, then display order: the spec's precedence for a gallery.</summary>
    private List<ImageView> Gallery(IEnumerable<ProductMedia> media) =>
        media.OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.DisplayOrder)
            .ThenBy(m => m.CreatedAt)
            .Select(m => new ImageView(m.Id, m.VariantId, storage.GetPublicUrl(m.StorageKey), m.AltText, m.IsPrimary, m.DisplayOrder))
            .ToList();

    private static string Summarize(IReadOnlyList<Guid> variantIds, IReadOnlyDictionary<Guid, VariantAvailability> stock)
    {
        var states = variantIds.Select(id => stock.GetValueOrDefault(id)?.Status ?? VariantAvailability.UnknownStatus).ToList();
        if (states.Any(s => s == VariantAvailability.InStockStatus))
        {
            return VariantAvailability.InStockStatus;
        }

        return states.Count > 0 && states.All(s => s == VariantAvailability.OutOfStockStatus)
            ? VariantAvailability.OutOfStockStatus
            : VariantAvailability.UnknownStatus;
    }

    private static string? Containment(ProductTypeDefinition? productType, IReadOnlyDictionary<string, string>? filters, bool options)
    {
        if (filters is null || filters.Count == 0)
        {
            return null;
        }

        if (productType is null)
        {
            throw new FilterWithoutTypeException();
        }

        var field = options ? "opt" : "spec";
        var document = new JsonObject();
        foreach (var (key, raw) in filters.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var definition = (options ? productType.FindOption(key) : productType.FindSpecification(key)) is { Filterable: true } found
                ? found
                : throw new DomainException("filter_key_invalid", $"'{key}' cannot be used as a filter for {productType.DisplayName}.", field: $"{field}.{key}");
            var value = AttributeDocument.ParseFilterValue(definition, raw, $"{field}.{key}");
            document[key] = JsonValue.Create(JsonDocument.Parse(AttributeDocument.ContainmentFor(key, value)).RootElement.GetProperty(key));
        }

        return document.ToJsonString();
    }

    private static bool TryParseSort(string? value, bool hasQuery, out ProductSort sort, out string code)
    {
        code = string.IsNullOrWhiteSpace(value) ? (hasQuery ? SortRelevance : SortNewest) : value.Trim().ToLowerInvariant();
        switch (code)
        {
            case SortRelevance:
                // Relevance needs search text; without it the newest products come first.
                sort = hasQuery ? ProductSort.Relevance : ProductSort.Newest;
                return true;
            case SortNewest: sort = ProductSort.Newest; return true;
            case SortPriceAscending: sort = ProductSort.PriceAscending; return true;
            case SortPriceDescending: sort = ProductSort.PriceDescending; return true;
            case SortName: sort = ProductSort.Name; return true;
            default: sort = default; return false;
        }
    }

    private static CategoryRef ToRef(CategoryRow row) => new(row.Id, row.Name, row.Slug);

    private sealed class FilterWithoutTypeException : Exception
    {
    }
}
