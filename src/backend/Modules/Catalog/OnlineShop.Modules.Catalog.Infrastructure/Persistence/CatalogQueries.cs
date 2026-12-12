using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Infrastructure.Persistence.Configurations;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence;

/// <summary>Read side of the Catalog: untracked EF Core queries against the catalog schema only.</summary>
internal sealed class CatalogQueries(CatalogDbContext db) : ICatalogQueries
{
    /// <summary>The taxonomy is small; this bound only protects against runaway data.</summary>
    private const int MaxCategories = 2000;

    public async Task<IReadOnlyList<CategoryRow>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories = await db.Categories.AsNoTracking()
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Take(MaxCategories)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Distinct published products in each category's subtree (a product in a parent and a child counts once).
        var counts = await db.Database.SqlQuery<CategoryCount>($"""
            WITH RECURSIVE subtree AS (
                SELECT id AS root_id, id FROM catalog.categories
                UNION ALL
                SELECT subtree.root_id, c.id FROM catalog.categories c JOIN subtree ON c.parent_category_id = subtree.id
            )
            SELECT subtree.root_id AS "CategoryId", count(DISTINCT pc.product_id) AS "ProductCount"
            FROM subtree
            JOIN catalog.product_categories pc ON pc.category_id = subtree.id
            JOIN catalog.products p ON p.id = pc.product_id AND p.status = 'PUBLISHED'
            GROUP BY subtree.root_id
            """).ToDictionaryAsync(c => c.CategoryId, c => (int)c.ProductCount, cancellationToken).ConfigureAwait(false);

        return categories.Select(c => new CategoryRow(
            c.Id,
            c.ParentCategoryId,
            c.Name,
            c.Slug,
            c.Description,
            c.DisplayOrder,
            CategoryStatusCodes.ToCode(c.Status),
            counts.GetValueOrDefault(c.Id),
            c.CreatedAt,
            c.UpdatedAt)).ToList();
    }

    public async Task<PagedResult<Brand>> ListBrandsAsync(bool includeArchived, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var query = db.Brands.AsNoTracking().Where(b => includeArchived || b.Status == BrandStatus.Active);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query.OrderBy(b => b.NameNormalized).Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PagedResult<Brand>(items, page.Page, page.PageSize, total);
    }

    public async Task<PagedResult<ProductSummaryRow>> SearchProductsAsync(
        ProductSearchCriteria criteria, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentNullException.ThrowIfNull(page);

        var products = db.Products.AsNoTracking().Where(p => p.Status == ProductStatus.Published);

        if (criteria.Query is { } text)
        {
            products = products.Where(p => EF.Property<NpgsqlTsVector>(p, ProductConfiguration.SearchVector)
                .Matches(EF.Functions.WebSearchToTsQuery(ProductConfiguration.TextSearchConfiguration, text)));
        }

        if (criteria.CategoryIds is { } categoryIds)
        {
            var ids = categoryIds.ToArray();
            products = products.Where(p => db.ProductCategories.Any(pc => pc.ProductId == p.Id && ids.Contains(pc.CategoryId)));
        }

        if (criteria.BrandId is { } brandId)
        {
            products = products.Where(p => p.BrandId == brandId);
        }

        if (criteria.ProductTypeCode is { } typeCode)
        {
            products = products.Where(p => p.ProductTypeCode == typeCode);
        }

        if (criteria.SpecificationContainment is { } specification)
        {
            products = products.Where(p => EF.Functions.JsonContains(p.Specifications, specification));
        }

        // Price and option filters must be met by one and the same ACTIVE variant.
        if (criteria.MinPrice is not null || criteria.MaxPrice is not null || criteria.OptionContainment is not null)
        {
            var variants = db.ProductVariants.Where(v => v.Status == VariantStatus.Active);
            if (criteria.MinPrice is { } min)
            {
                variants = variants.Where(v => v.Price >= min);
            }

            if (criteria.MaxPrice is { } max)
            {
                variants = variants.Where(v => v.Price <= max);
            }

            if (criteria.OptionContainment is { } option)
            {
                variants = variants.Where(v => EF.Functions.JsonContains(v.OptionValues, option));
            }

            products = products.Where(p => variants.Any(v => v.ProductId == p.Id));
        }

        var total = await products.CountAsync(cancellationToken).ConfigureAwait(false);

        var projected = products.Select(p => new
        {
            Product = p,
            MinPrice = db.ProductVariants.Where(v => v.ProductId == p.Id && v.Status == VariantStatus.Active).Min(v => (decimal?)v.Price),
            MaxPrice = db.ProductVariants.Where(v => v.ProductId == p.Id && v.Status == VariantStatus.Active).Max(v => (decimal?)v.Price),
            Rank = criteria.Query == null
                ? 0f
                : EF.Property<NpgsqlTsVector>(p, ProductConfiguration.SearchVector)
                    .Rank(EF.Functions.WebSearchToTsQuery(ProductConfiguration.TextSearchConfiguration, criteria.Query)),
        });

        projected = criteria.Sort switch
        {
            ProductSort.Relevance => projected.OrderByDescending(x => x.Rank).ThenByDescending(x => x.Product.PublishedAt).ThenBy(x => x.Product.Id),
            ProductSort.PriceAscending => projected.OrderBy(x => x.MinPrice == null).ThenBy(x => x.MinPrice).ThenBy(x => x.Product.Id),
            ProductSort.PriceDescending => projected.OrderBy(x => x.MinPrice == null).ThenByDescending(x => x.MinPrice).ThenBy(x => x.Product.Id),
            ProductSort.Name => projected.OrderBy(x => x.Product.Name).ThenBy(x => x.Product.Id),
            _ => projected.OrderByDescending(x => x.Product.PublishedAt).ThenByDescending(x => x.Product.Id),
        };

        var rows = await projected
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(x => new
            {
                x.Product.Id,
                x.Product.Slug,
                x.Product.Name,
                x.Product.BrandId,
                Brand = db.Brands.Where(b => b.Id == x.Product.BrandId).Select(b => new { b.Name, b.Slug }).FirstOrDefault(),
                x.Product.ProductTypeCode,
                x.MinPrice,
                x.MaxPrice,
                VariantIds = db.ProductVariants
                    .Where(v => v.ProductId == x.Product.Id && v.Status == VariantStatus.Active)
                    .OrderBy(v => v.Price)
                    .Select(v => v.Id)
                    .ToList(),
                Image = db.ProductMedia
                    .Where(m => m.ProductId == x.Product.Id && m.Status == MediaStatus.Active)
                    .OrderBy(m => m.VariantId != null)
                    .ThenByDescending(m => m.IsPrimary)
                    .ThenBy(m => m.DisplayOrder)
                    .ThenBy(m => m.CreatedAt)
                    .Select(m => new { m.StorageKey, m.AltText })
                    .FirstOrDefault(),
                x.Product.PublishedAt,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows.Select(r => new ProductSummaryRow(
            r.Id,
            r.Slug,
            r.Name,
            r.BrandId,
            r.Brand?.Name,
            r.Brand?.Slug,
            r.ProductTypeCode,
            r.MinPrice,
            r.MaxPrice,
            r.VariantIds,
            r.Image?.StorageKey,
            r.Image?.AltText,
            r.PublishedAt)).ToList();
        return new PagedResult<ProductSummaryRow>(items, page.Page, page.PageSize, total);
    }

    public async Task<PagedResult<AdminProductRow>> ListAdminProductsAsync(
        AdminProductFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);
        var products = db.Products.AsNoTracking();
        if (!string.IsNullOrEmpty(filter.Query))
        {
            var pattern = "%" + filter.Query.Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal) + "%";
            products = products.Where(p => EF.Functions.ILike(p.Name, pattern) || EF.Functions.ILike(p.Slug, pattern)
                || db.ProductVariants.Any(v => v.ProductId == p.Id && EF.Functions.ILike(v.Sku, pattern)));
        }

        if (filter.Status is { } status)
        {
            products = products.Where(p => p.Status == status);
        }

        var total = await products.CountAsync(cancellationToken).ConfigureAwait(false);
        var rows = await products
            .OrderByDescending(p => p.UpdatedAt)
            .ThenBy(p => p.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(p => new
            {
                p.Id,
                p.Slug,
                p.Name,
                p.Status,
                p.ProductTypeCode,
                BrandName = db.Brands.Where(b => b.Id == p.BrandId).Select(b => b.Name).FirstOrDefault(),
                VariantCount = db.ProductVariants.Count(v => v.ProductId == p.Id),
                ActiveVariantCount = db.ProductVariants.Count(v => v.ProductId == p.Id && v.Status == VariantStatus.Active),
                p.UpdatedAt,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows.Select(r => new AdminProductRow(
            r.Id, r.Slug, r.Name, ProductStatusCodes.ToCode(r.Status), r.ProductTypeCode, r.BrandName, r.VariantCount,
            r.ActiveVariantCount, r.UpdatedAt)).ToList();
        return new PagedResult<AdminProductRow>(items, page.Page, page.PageSize, total);
    }

    public async Task<ProductAggregate?> GetProductAsync(Guid productId, CancellationToken cancellationToken) =>
        await LoadAsync(await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

    public async Task<ProductAggregate?> GetProductBySlugAsync(string slug, CancellationToken cancellationToken) =>
        await LoadAsync(await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Slug == slug, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<PurchaseRow>> GetPurchaseRowsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken)
    {
        var ids = variantIds.ToArray();
        var rows = await db.ProductVariants.AsNoTracking()
            .Where(v => ids.Contains(v.Id))
            .Join(db.Products.AsNoTracking(), v => v.ProductId, p => p.Id, (v, p) => new { Variant = v, Product = p })
            .Select(x => new
            {
                x.Variant,
                x.Product,
                BrandName = db.Brands.Where(b => b.Id == x.Product.BrandId).Select(b => b.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var productIds = rows.Select(r => r.Product.Id).Distinct().ToArray();
        var memberships = await db.ProductCategories.AsNoTracking()
            .Where(pc => productIds.Contains(pc.ProductId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var byProduct = memberships.ToLookup(pc => pc.ProductId, pc => pc.CategoryId);

        return rows.Select(r => new PurchaseRow(r.Product, r.Variant, r.BrandName, byProduct[r.Product.Id].ToList())).ToList();
    }

    private async Task<ProductAggregate?> LoadAsync(Product? product, CancellationToken cancellationToken)
    {
        if (product is null)
        {
            return null;
        }

        var brand = product.BrandId is { } brandId
            ? await db.Brands.AsNoTracking().SingleOrDefaultAsync(b => b.Id == brandId, cancellationToken).ConfigureAwait(false)
            : null;
        var categoryIds = await db.ProductCategories.AsNoTracking()
            .Where(pc => pc.ProductId == product.Id)
            .Select(pc => pc.CategoryId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var variants = await db.ProductVariants.AsNoTracking()
            .Where(v => v.ProductId == product.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var media = await db.ProductMedia.AsNoTracking()
            .Where(m => m.ProductId == product.Id && m.Status != MediaStatus.Deleted)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new ProductAggregate(product, brand, categoryIds, variants, media);
    }

    private sealed class CategoryCount
    {
        public Guid CategoryId { get; set; }

        public long ProductCount { get; set; }
    }
}
