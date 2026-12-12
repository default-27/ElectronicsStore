namespace OnlineShop.Modules.Catalog.Contracts;

/// <summary>
/// Request (request/response): the current Catalog purchase snapshot of the given variants, as used by Cart
/// and Checkout. The read is the ordering point between deactivation and Checkout Confirm. At most
/// <see cref="MaxVariants"/> IDs per request.
/// </summary>
public sealed record GetVariantPurchaseSnapshots(IReadOnlyList<Guid> VariantIds)
{
    public const int MaxVariants = 100;
}

/// <summary>Response to <see cref="GetVariantPurchaseSnapshots"/>. Unknown IDs are listed in <see cref="MissingVariantIds"/>.</summary>
public sealed record VariantPurchaseSnapshots(IReadOnlyList<VariantPurchaseSnapshot> Items, IReadOnlyList<Guid> MissingVariantIds);

/// <param name="OptionValuesJson">Canonical JSON object of the variant's options (<c>{}</c> for a default variant).</param>
/// <param name="UnitPrice">Current price in <paramref name="Currency"/> (always <c>USD</c> in V1).</param>
/// <param name="IsPurchasable">Product PUBLISHED and variant ACTIVE at read time. Stock is Inventory's concern.</param>
/// <param name="CategoryIds">Distinct assigned category IDs plus all their ancestors.</param>
public sealed record VariantPurchaseSnapshot(
    Guid ProductId,
    Guid VariantId,
    string ProductName,
    string? BrandName,
    string? ModelName,
    string? ModelNumber,
    string VariantDisplayName,
    string Sku,
    string OptionValuesJson,
    decimal UnitPrice,
    string Currency,
    int MaxPerCheckoutQuantity,
    bool IsPurchasable,
    string ProductStatus,
    string VariantStatus,
    IReadOnlyList<Guid> CategoryIds);
