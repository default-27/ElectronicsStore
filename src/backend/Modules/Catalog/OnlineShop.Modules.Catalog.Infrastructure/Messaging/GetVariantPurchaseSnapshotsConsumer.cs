using MassTransit;
using OnlineShop.Modules.Catalog.Application.Purchase;
using OnlineShop.Modules.Catalog.Contracts;

namespace OnlineShop.Modules.Catalog.Infrastructure.Messaging;

/// <summary>Answers <see cref="GetVariantPurchaseSnapshots"/> (read-only, no outbox needed).</summary>
public sealed class GetVariantPurchaseSnapshotsConsumer(VariantPurchaseSnapshotService snapshots) : IConsumer<GetVariantPurchaseSnapshots>
{
    public async Task Consume(ConsumeContext<GetVariantPurchaseSnapshots> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var result = await snapshots.GetAsync(context.Message.VariantIds ?? [], context.CancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            // A permanent rejection (too many IDs): fail the request instead of retrying it.
            throw new ArgumentException(result.Error!.Message, nameof(context));
        }

        await context.RespondAsync(result.Value).ConfigureAwait(false);
    }
}
