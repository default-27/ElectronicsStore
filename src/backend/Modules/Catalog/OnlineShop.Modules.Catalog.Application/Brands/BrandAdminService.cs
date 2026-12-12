using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Brands;

namespace OnlineShop.Modules.Catalog.Application.Brands;

public sealed record BrandInput(string? Name, string? Slug);

/// <summary>Brand administration. Brands are archived, never hard-deleted (product/order history stays valid).</summary>
public sealed class BrandAdminService(
    IBrandRepository brands,
    ICatalogQueries queries,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<PagedResult<BrandView>> ListAsync(bool includeArchived, PageRequest page, CancellationToken cancellationToken)
    {
        var result = await queries.ListBrandsAsync(includeArchived, page, cancellationToken).ConfigureAwait(false);
        return new PagedResult<BrandView>(result.Items.Select(BrandView.From).ToList(), result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<Result<BrandView>> GetAsync(Guid brandId, CancellationToken cancellationToken) =>
        await brands.GetByIdAsync(brandId, cancellationToken).ConfigureAwait(false) is { } brand
            ? BrandView.From(brand)
            : CatalogErrors.BrandNotFound;

    public Task<Result<BrandView>> CreateAsync(BrandInput input, CancellationToken cancellationToken) =>
        UseCase.Run<BrandView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var now = clock.GetUtcNow();
            var brand = Brand.Create(Guid.CreateVersion7(now), input.Name, input.Slug, now);
            brands.Add(brand);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return BrandView.From(brand);
        });

    public Task<Result<BrandView>> UpdateAsync(Guid brandId, BrandInput input, CancellationToken cancellationToken) =>
        Change(brandId, brand => brand.Update(input?.Name, input?.Slug, clock.GetUtcNow()), cancellationToken);

    /// <summary>Takes the brand row lock, so it waits for (and then blocks) product writes holding a share lock.</summary>
    public Task<Result<BrandView>> ArchiveAsync(Guid brandId, CancellationToken cancellationToken) =>
        Change(brandId, brand => brand.Archive(clock.GetUtcNow()), cancellationToken);

    public Task<Result<BrandView>> RestoreAsync(Guid brandId, CancellationToken cancellationToken) =>
        Change(brandId, brand => brand.Restore(clock.GetUtcNow()), cancellationToken);

    private Task<Result<BrandView>> Change(Guid brandId, Action<Brand> change, CancellationToken cancellationToken) =>
        UseCase.Run<BrandView>(async () =>
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await brands.GetByIdForUpdateAsync(brandId, cancellationToken).ConfigureAwait(false) is not { } brand)
            {
                return CatalogErrors.BrandNotFound;
            }

            change(brand);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return BrandView.From(brand);
        });
}
