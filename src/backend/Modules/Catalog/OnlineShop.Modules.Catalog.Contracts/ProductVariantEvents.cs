namespace OnlineShop.Modules.Catalog.Contracts;

/// <summary>
/// Event: a variant was created (in DRAFT). Inventory initializes its zero-stock balance row from it.
/// Published through the Catalog Bus Outbox in the same transaction as the variant row.
/// </summary>
public sealed record ProductVariantCreated(Guid VariantId, Guid ProductId, string Sku, DateTimeOffset CreatedAt);

/// <summary>
/// Event: whether a variant may be purchased changed. A variant is purchasable when its product is
/// <c>PUBLISHED</c> and the variant is <c>ACTIVE</c>. Published for the variant on activate/archive and for
/// every variant of a product on publish/archive, when the flag actually changes.
/// Consumers must not assume ordering; re-read <see cref="GetVariantPurchaseSnapshots"/> when current state matters.
/// </summary>
public sealed record ProductVariantPurchasabilityChanged(
    Guid VariantId,
    Guid ProductId,
    bool IsPurchasable,
    string ProductStatus,
    string VariantStatus,
    DateTimeOffset ChangedAt);
