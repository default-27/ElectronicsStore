using System.Text.Json;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Application.Products;

/// <param name="OptionValues">JSON object of option values; null or <c>{}</c> for the default (option-less) variant.</param>
/// <param name="DisplayName">Blank means <c>Standard</c>.</param>
public sealed record VariantInput(string? Sku, string? DisplayName, JsonElement? OptionValues, decimal? Price, short? MaxPerCheckoutQuantity);

/// <summary>
/// Variant administration (FR-ADMIN-PROD-003, FR-CAT-003/004/005). Every change takes the parent product's row lock
/// first, which serializes it with publish/archive of that product.
/// </summary>
public sealed class VariantAdminService(
    IProductRepository products,
    IVariantRepository variants,
    ICatalogMessagePublisher publisher,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public static readonly UseCaseError PriceRequired = new("price_required", "Price is required.", ErrorKind.Validation, "price");

    public Task<Result<VariantAdminView>> CreateAsync(Guid productId, VariantInput input, CancellationToken cancellationToken) =>
        UseCase.Run<VariantAdminView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            if (input.Price is not { } price)
            {
                return PriceRequired;
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await products.GetByIdForUpdateAsync(productId, cancellationToken).ConfigureAwait(false) is not { } product)
            {
                return CatalogErrors.ProductNotFound;
            }

            var options = AttributeDocument.Canonicalize(product.ProductType.Options, input.OptionValues, "optionValues");
            var variant = ProductVariant.Create(
                Guid.CreateVersion7(now), product.Id, input.Sku, input.DisplayName, options, price, input.MaxPerCheckoutQuantity, now);
            variants.Add(variant);
            await publisher.PublishAsync(new ProductVariantCreated(variant.Id, product.Id, variant.Sku, now), cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return VariantAdminView.From(variant);
        });

    /// <summary>Full update. SKU/options may only change while the variant is a DRAFT.</summary>
    public Task<Result<VariantAdminView>> UpdateAsync(Guid productId, Guid variantId, VariantInput input, CancellationToken cancellationToken) =>
        Change(
            productId,
            variantId,
            (product, variant, now) =>
            {
                ArgumentNullException.ThrowIfNull(input);
                var options = AttributeDocument.Canonicalize(product.ProductType.Options, input.OptionValues, "optionValues");
                variant.ChangeIdentity(input.Sku, options, now);
                variant.Update(
                    input.DisplayName,
                    input.Price ?? throw new Domain.Common.DomainException("price_required", "Price is required.", field: "price"),
                    input.MaxPerCheckoutQuantity ?? variant.MaxPerCheckoutQuantity,
                    now);
            },
            cancellationToken);

    public Task<Result<VariantAdminView>> ActivateAsync(Guid productId, Guid variantId, CancellationToken cancellationToken) =>
        Change(productId, variantId, (_, variant, now) => variant.Activate(now), cancellationToken);

    /// <summary>Soft deactivation (FR-CAT-017). Allowed even for the last active variant of a published product.</summary>
    public Task<Result<VariantAdminView>> ArchiveAsync(Guid productId, Guid variantId, CancellationToken cancellationToken) =>
        Change(productId, variantId, (_, variant, now) => variant.Archive(now), cancellationToken);

    private Task<Result<VariantAdminView>> Change(
        Guid productId, Guid variantId, Action<Product, ProductVariant, DateTimeOffset> change, CancellationToken cancellationToken) =>
        UseCase.Run<VariantAdminView>(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await products.GetByIdForUpdateAsync(productId, cancellationToken).ConfigureAwait(false) is not { } product)
            {
                return CatalogErrors.ProductNotFound;
            }

            if (await variants.GetTrackedAsync(variantId, cancellationToken).ConfigureAwait(false) is not { } variant
                || variant.ProductId != product.Id)
            {
                return CatalogErrors.VariantNotFound;
            }

            var wasPurchasable = PurchasabilityEvents.IsPurchasable(product, variant);
            change(product, variant, now);
            await PurchasabilityEvents.PublishIfChangedAsync(publisher, wasPurchasable, product, variant, now, cancellationToken)
                .ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return VariantAdminView.From(variant);
        });
}
