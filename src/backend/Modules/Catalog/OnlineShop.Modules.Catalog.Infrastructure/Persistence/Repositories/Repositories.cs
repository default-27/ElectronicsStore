using Microsoft.EntityFrameworkCore;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence.Repositories;

// Plain reads are AsNoTracking. Locking reads use FromSql ... FOR UPDATE / FOR SHARE and return tracked entities.
// ICatalogUnitOfWork.BeginTransactionAsync clears the change tracker, so locked reads always see the current row.

internal sealed class BrandRepository(CatalogDbContext db) : IBrandRepository
{
    public Task<Brand?> GetByIdAsync(Guid brandId, CancellationToken cancellationToken) =>
        db.Brands.AsNoTracking().SingleOrDefaultAsync(b => b.Id == brandId, cancellationToken);

    public Task<Brand?> GetByIdForUpdateAsync(Guid brandId, CancellationToken cancellationToken) =>
        db.Brands.FromSql($"SELECT * FROM catalog.brands WHERE id = {brandId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    public Task<Brand?> GetByIdForShareAsync(Guid brandId, CancellationToken cancellationToken) =>
        db.Brands.FromSql($"SELECT * FROM catalog.brands WHERE id = {brandId} FOR SHARE").SingleOrDefaultAsync(cancellationToken);

    public Task<Brand?> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        db.Brands.AsNoTracking().SingleOrDefaultAsync(b => b.Slug == slug, cancellationToken);

    public void Add(Brand brand) => db.Brands.Add(brand);
}

internal sealed class CategoryRepository(CatalogDbContext db) : ICategoryRepository
{
    /// <summary>Upper bound on hierarchy depth; protects the recursive query even if bad data ever existed.</summary>
    private const int MaxDepth = 64;

    public Task<Category?> GetByIdForUpdateAsync(Guid categoryId, CancellationToken cancellationToken) =>
        db.Categories.FromSql($"SELECT * FROM catalog.categories WHERE id = {categoryId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetSelfAndAncestorIdsAsync(Guid categoryId, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<Guid>($"""
            WITH RECURSIVE chain AS (
                SELECT id, parent_category_id, 0 AS depth FROM catalog.categories WHERE id = {categoryId}
                UNION ALL
                SELECT c.id, c.parent_category_id, chain.depth + 1
                FROM catalog.categories c
                JOIN chain ON c.id = chain.parent_category_id
                WHERE chain.depth < {MaxDepth}
            )
            SELECT id AS "Value" FROM chain ORDER BY depth
            """).ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<Category>> GetByIdsAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken) =>
        categoryIds.Count == 0
            ? []
            : await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id)).ToListAsync(cancellationToken).ConfigureAwait(false);

    public void Add(Category category) => db.Categories.Add(category);
}

/// <summary>Transaction-scoped PostgreSQL advisory lock serializing category parent changes.</summary>
internal sealed class CategoryHierarchyLock(CatalogDbContext db) : ICategoryHierarchyLock
{
    /// <summary>Arbitrary constant identifying the Catalog category hierarchy lock.</summary>
    private const long LockKey = 0x0CA7_A10C_0001;

    public Task AcquireAsync(CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockKey})", cancellationToken);
}

internal sealed class ProductRepository(CatalogDbContext db) : IProductRepository
{
    public Task<Product?> GetByIdAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId, cancellationToken);

    public Task<Product?> GetByIdForUpdateAsync(Guid productId, CancellationToken cancellationToken) =>
        db.Products.FromSql($"SELECT * FROM catalog.products WHERE id = {productId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetCategoryIdsAsync(Guid productId, CancellationToken cancellationToken) =>
        await db.ProductCategories.AsNoTracking()
            .Where(pc => pc.ProductId == productId)
            .Select(pc => pc.CategoryId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task ReplaceCategoriesAsync(
        Guid productId, IReadOnlyCollection<Guid> categoryIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var keep = categoryIds.ToArray();
        await db.ProductCategories
            .Where(pc => pc.ProductId == productId && !keep.Contains(pc.CategoryId))
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var categoryId in keep)
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO catalog.product_categories (product_id, category_id, created_at)
                VALUES ({productId}, {categoryId}, {now})
                ON CONFLICT (product_id, category_id) DO NOTHING
                """,
                cancellationToken).ConfigureAwait(false);
        }
    }

    public void Add(Product product) => db.Products.Add(product);
}

internal sealed class VariantRepository(CatalogDbContext db) : IVariantRepository
{
    public Task<ProductVariant?> GetAsync(Guid variantId, CancellationToken cancellationToken) =>
        db.ProductVariants.AsNoTracking().SingleOrDefaultAsync(v => v.Id == variantId, cancellationToken);

    public Task<ProductVariant?> GetTrackedAsync(Guid variantId, CancellationToken cancellationToken) =>
        db.ProductVariants.SingleOrDefaultAsync(v => v.Id == variantId, cancellationToken);

    public async Task<IReadOnlyList<ProductVariant>> ListTrackedByProductAsync(Guid productId, CancellationToken cancellationToken) =>
        await db.ProductVariants.Where(v => v.ProductId == productId).ToListAsync(cancellationToken).ConfigureAwait(false);

    public Task<bool> AnyActiveAsync(Guid productId, CancellationToken cancellationToken) =>
        db.ProductVariants.AnyAsync(v => v.ProductId == productId && v.Status == VariantStatus.Active, cancellationToken);

    public void Add(ProductVariant variant) => db.ProductVariants.Add(variant);
}

internal sealed class MediaRepository(CatalogDbContext db) : IMediaRepository
{
    public Task<ProductMedia?> GetAsync(Guid mediaId, CancellationToken cancellationToken) =>
        db.ProductMedia.AsNoTracking().SingleOrDefaultAsync(m => m.Id == mediaId, cancellationToken);

    public Task<ProductMedia?> GetTrackedAsync(Guid mediaId, CancellationToken cancellationToken) =>
        db.ProductMedia.SingleOrDefaultAsync(m => m.Id == mediaId, cancellationToken);

    public Task<ProductMedia?> GetActivePrimaryTrackedAsync(Guid productId, Guid? variantId, CancellationToken cancellationToken) =>
        db.ProductMedia.SingleOrDefaultAsync(
            m => m.ProductId == productId && m.VariantId == variantId && m.IsPrimary && m.Status == MediaStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyList<ProductMedia>> ListByProductAsync(Guid productId, CancellationToken cancellationToken) =>
        await db.ProductMedia.AsNoTracking()
            .Where(m => m.ProductId == productId && m.Status != MediaStatus.Deleted)
            .OrderBy(m => m.VariantId)
            .ThenBy(m => m.DisplayOrder)
            .ThenBy(m => m.CreatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public void Add(ProductMedia media) => db.ProductMedia.Add(media);
}
