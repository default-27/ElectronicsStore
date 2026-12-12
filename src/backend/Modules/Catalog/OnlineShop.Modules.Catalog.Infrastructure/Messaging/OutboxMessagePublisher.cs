using OnlineShop.BuildingBlocks.Infrastructure.Messaging;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Infrastructure.Persistence;

namespace OnlineShop.Modules.Catalog.Infrastructure.Messaging;

/// <summary>
/// Publishes through this module's typed Bus Outbox bound to <c>CatalogDbContext</c>: the message is
/// written in the same transaction as the business change and delivered only after commit.
/// </summary>
internal sealed class OutboxMessagePublisher(ModuleBusOutbox<CatalogDbContext> outbox) : ICatalogMessagePublisher
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class => outbox.PublishEndpoint.Publish(message, cancellationToken);
}
