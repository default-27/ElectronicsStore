using System.Text.Json;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Application.Products;

/// <param name="ProductTypeCode">Required on create; ignored on update (the type is fixed).</param>
/// <param name="CategoryIds">When not null, replaces the product's category memberships.</param>
public sealed record ProductInput(
    string? ProductTypeCode,
    Guid? BrandId,
    string? Name,
    string? Slug,
    string? Description,
    string? ModelName,
    string? ModelNumber,
    JsonElement? Specifications,
    IReadOnlyList<Guid>? CategoryIds);

/// <summary>
/// Product administration (FR-ADMIN-PROD-001/002/004/005, FR-CAT-016). Writes lock the brand row (share) and then
/// the product row (update). Publish counts ACTIVE variants while holding the product lock; variant changes take
/// the same lock, so publish and "archive last variant" serialize.
/// </summary>
public sealed class ProductAdminService(
    IProductRepository products,
    IVariantRepository variants,
    IBrandRepository brands,
    ICategoryRepository categories,
    ICatalogQueries queries,
    ICatalogMessagePublisher publisher,
    IProductMediaStorage storage,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<PagedResult<AdminProductRow>> ListAsync(
        string? query, string? status, PageRequest page, CancellationToken cancellationToken)
    {
        ProductStatus? statusFilter = ProductStatusCodes.TryFromCode(status, out var parsed) ? parsed : null;
        return await queries.ListAdminProductsAsync(new AdminProductFilter(query?.Trim(), statusFilter), page, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<Result<AdminProductView>> GetAsync(Guid productId, CancellationToken cancellationToken) =>
        await queries.GetProductAsync(productId, cancellationToken).ConfigureAwait(false) is { } aggregate
            ? AdminProductView.From(aggregate, storage)
            : CatalogErrors.ProductNotFound;

    public async Task<Result<AdminProductView>> CreateAsync(ProductInput input, CancellationToken cancellationToken)
    {
        var created = await UseCase.Run<Guid>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var productType = ProductTypeRegistry.Get(input.ProductTypeCode);
            var details = ProductDetails.Create(input.Name, input.Slug, input.Description, input.ModelName, input.ModelNumber);
            var specifications = AttributeDocument.Canonicalize(productType.Specifications, input.Specifications, "specifications");
            var now = clock.GetUtcNow();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await CheckBrandAsync(input.BrandId, currentBrandId: null, cancellationToken).ConfigureAwait(false) is { } brandError)
            {
                return brandError;
            }

            var product = Product.CreateDraft(Guid.CreateVersion7(now), productType, input.BrandId, details, specifications, now);
            products.Add(product);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (input.CategoryIds is { } categoryIds)
            {
                if (await ReplaceCategoriesAsync(product.Id, categoryIds, now, cancellationToken).ConfigureAwait(false) is { } error)
                {
                    return error;
                }
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return product.Id;
        }).ConfigureAwait(false);

        return created.IsSuccess ? await GetAsync(created.Value, cancellationToken).ConfigureAwait(false) : created.Error!;
    }

    public async Task<Result<AdminProductView>> UpdateAsync(Guid productId, ProductInput input, CancellationToken cancellationToken)
    {
        var updated = await UseCase.Run(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var details = ProductDetails.Create(input.Name, input.Slug, input.Description, input.ModelName, input.ModelNumber);
            var now = clock.GetUtcNow();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (input.BrandId is { } brandId)
            {
                // Lock order: brand (share) before product (update).
                if (await brands.GetByIdForShareAsync(brandId, cancellationToken).ConfigureAwait(false) is null)
                {
                    return CatalogErrors.BrandNotFound with { Kind = ErrorKind.Validation, Field = "brandId" };
                }
            }

            if (await products.GetByIdForUpdateAsync(productId, cancellationToken).ConfigureAwait(false) is not { } product)
            {
                return CatalogErrors.ProductNotFound;
            }

            if (await CheckBrandAsync(input.BrandId, product.BrandId, cancellationToken).ConfigureAwait(false) is { } brandError)
            {
                return brandError;
            }

            var specifications = AttributeDocument.Canonicalize(product.ProductType.Specifications, input.Specifications, "specifications");
            product.Update(input.BrandId, details, specifications, now);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            if (input.CategoryIds is { } categoryIds)
            {
                if (await ReplaceCategoriesAsync(product.Id, categoryIds, now, cancellationToken).ConfigureAwait(false) is { } error)
                {
                    return error;
                }
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }).ConfigureAwait(false);

        return updated.IsSuccess ? await GetAsync(productId, cancellationToken).ConfigureAwait(false) : updated.Error!;
    }

    /// <summary>FR-ADMIN-PROD-004. Requires an ACTIVE variant, read under the product row lock.</summary>
    public Task<Result<AdminProductView>> PublishAsync(Guid productId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(
            productId,
            async (product, now) =>
            {
                var hasActiveVariant = await variants.AnyActiveAsync(product.Id, cancellationToken).ConfigureAwait(false);
                product.Publish(hasActiveVariant, now);
            },
            cancellationToken);

    /// <summary>FR-ADMIN-PROD-005 / FR-CAT-016: soft deactivation; nothing is deleted.</summary>
    public Task<Result<AdminProductView>> ArchiveAsync(Guid productId, CancellationToken cancellationToken) =>
        ChangeStatusAsync(
            productId,
            (product, now) =>
            {
                product.Archive(now);
                return Task.CompletedTask;
            },
            cancellationToken);

    private async Task<Result<AdminProductView>> ChangeStatusAsync(
        Guid productId, Func<Product, DateTimeOffset, Task> change, CancellationToken cancellationToken)
    {
        var changed = await UseCase.Run(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await products.GetByIdForUpdateAsync(productId, cancellationToken).ConfigureAwait(false) is not { } product)
            {
                return CatalogErrors.ProductNotFound;
            }

            var productVariants = await variants.ListTrackedByProductAsync(productId, cancellationToken).ConfigureAwait(false);
            var before = productVariants.ToDictionary(v => v.Id, v => PurchasabilityEvents.IsPurchasable(product, v));

            await change(product, now).ConfigureAwait(false);

            foreach (var variant in productVariants)
            {
                await PurchasabilityEvents.PublishIfChangedAsync(publisher, before[variant.Id], product, variant, now, cancellationToken)
                    .ConfigureAwait(false);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }).ConfigureAwait(false);

        return changed.IsSuccess ? await GetAsync(productId, cancellationToken).ConfigureAwait(false) : changed.Error!;
    }

    /// <summary>
    /// New brand assignments need an ACTIVE brand, read with a share lock so a concurrent archive waits for
    /// this transaction. Keeping an already-assigned (possibly archived) brand stays valid.
    /// </summary>
    private async Task<UseCaseError?> CheckBrandAsync(Guid? brandId, Guid? currentBrandId, CancellationToken cancellationToken)
    {
        if (brandId is not { } id || id == currentBrandId)
        {
            return null;
        }

        var brand = await brands.GetByIdForShareAsync(id, cancellationToken).ConfigureAwait(false);
        if (brand is null)
        {
            return CatalogErrors.BrandNotFound with { Kind = ErrorKind.Validation, Field = "brandId" };
        }

        return brand.IsActive ? null : CatalogErrors.BrandNotActive;
    }

    private async Task<UseCaseError?> ReplaceCategoriesAsync(
        Guid productId, IReadOnlyList<Guid> categoryIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var distinct = categoryIds.Distinct().ToList();
        var current = await products.GetCategoryIdsAsync(productId, cancellationToken).ConfigureAwait(false);
        var found = await categories.GetByIdsAsync(distinct, cancellationToken).ConfigureAwait(false);
        if (found.Count != distinct.Count)
        {
            return CatalogErrors.CategoryUnknown;
        }

        // Keeping an existing membership in a since-archived category is allowed; adding a new one is not.
        if (found.Any(c => c.Status == CategoryStatus.Archived && !current.Contains(c.Id)))
        {
            return CatalogErrors.CategoryArchived;
        }

        await products.ReplaceCategoriesAsync(productId, distinct, now, cancellationToken).ConfigureAwait(false);
        return null;
    }
}
