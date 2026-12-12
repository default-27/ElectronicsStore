using OnlineShop.Modules.Catalog.Application.Abstractions;

namespace OnlineShop.Modules.Catalog.Infrastructure.Availability;

/// <summary>
/// Placeholder until Inventory (Phase 03) publishes its availability contract: every variant is reported as
/// <see cref="VariantAvailability.Unknown"/>. Catalog never reads Inventory tables; Phase 03 replaces this adapter
/// with one that calls the Inventory public contract.
/// </summary>
internal sealed class UnknownVariantAvailabilityReader : IVariantAvailabilityReader
{
    public Task<IReadOnlyDictionary<Guid, VariantAvailability>> GetAsync(
        IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(variantIds);
        IReadOnlyDictionary<Guid, VariantAvailability> result = variantIds.Distinct().ToDictionary(id => id, _ => VariantAvailability.Unknown);
        return Task.FromResult(result);
    }
}
