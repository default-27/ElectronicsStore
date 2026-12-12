using OnlineShop.BuildingBlocks.Infrastructure.Messaging;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Infrastructure.Persistence;

namespace OnlineShop.Modules.Accounts.Infrastructure.Messaging;

/// <summary>
/// Publishes through this module's typed Bus Outbox bound to <c>AccountsDbContext</c>: the message is
/// written in the same transaction as the business change and delivered only after commit.
/// </summary>
internal sealed class OutboxMessagePublisher(ModuleBusOutbox<AccountsDbContext> outbox) : IAccountsMessagePublisher
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class => outbox.PublishEndpoint.Publish(message, cancellationToken);
}
