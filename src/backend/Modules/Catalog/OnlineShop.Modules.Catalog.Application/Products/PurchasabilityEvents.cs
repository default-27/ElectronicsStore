using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Application.Products;

/// <summary>Purchasable = product PUBLISHED and variant ACTIVE. Emits the change event only when the flag flips.</summary>
internal static class PurchasabilityEvents
{
    public static bool IsPurchasable(Product product, ProductVariant variant) => product.IsPublished && variant.IsActive;

    public static Task PublishIfChangedAsync(
        ICatalogMessagePublisher publisher,
        bool wasPurchasable,
        Product product,
        ProductVariant variant,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var isPurchasable = IsPurchasable(product, variant);
        if (isPurchasable == wasPurchasable)
        {
            return Task.CompletedTask;
        }

        return publisher.PublishAsync(
            new ProductVariantPurchasabilityChanged(
                variant.Id,
                product.Id,
                isPurchasable,
                ProductStatusCodes.ToCode(product.Status),
                VariantStatusCodes.ToCode(variant.Status),
                now),
            cancellationToken);
    }
}
