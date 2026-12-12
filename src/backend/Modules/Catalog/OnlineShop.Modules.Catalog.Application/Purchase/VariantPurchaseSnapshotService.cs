using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Application.Purchase;

/// <summary>
/// Answers <see cref="GetVariantPurchaseSnapshots"/> for Cart/Checkout (FR-CAT-017). Purchasable means product
/// PUBLISHED and variant ACTIVE at this read; the read is the ordering point between deactivation and Confirm.
/// Category IDs include all ancestors (Promotions category restrictions).
/// </summary>
public sealed class VariantPurchaseSnapshotService(ICatalogQueries queries)
{
    public async Task<Result<VariantPurchaseSnapshots>> GetAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(variantIds);
        var distinct = variantIds.Distinct().ToList();
        if (distinct.Count > GetVariantPurchaseSnapshots.MaxVariants)
        {
            return CatalogErrors.TooManyVariants;
        }

        var rows = distinct.Count == 0 ? [] : await queries.GetPurchaseRowsAsync(distinct, cancellationToken).ConfigureAwait(false);
        var tree = new CategoryTree(rows.Count == 0 ? [] : await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false));

        var items = rows.Select(row => new VariantPurchaseSnapshot(
            row.Product.Id,
            row.Variant.Id,
            row.Product.Name,
            row.BrandName,
            row.Product.ModelName,
            row.Product.ModelNumber,
            row.Variant.DisplayName,
            row.Variant.Sku,
            row.Variant.OptionValues,
            row.Variant.Price,
            Currency.Usd,
            row.Variant.MaxPerCheckoutQuantity,
            row.Product.IsPublished && row.Variant.IsActive,
            ProductStatusCodes.ToCode(row.Product.Status),
            VariantStatusCodes.ToCode(row.Variant.Status),
            tree.WithAncestors(row.CategoryIds))).ToList();
        var found = items.Select(i => i.VariantId).ToHashSet();
        return new VariantPurchaseSnapshots(items, distinct.Where(id => !found.Contains(id)).ToList());
    }
}
