using MassTransit;
using OnlineShop.Modules.Accounts.Application.Abstractions;

namespace OnlineShop.Modules.Accounts.Infrastructure.Messaging;

/// <summary>
/// Publishes through the scoped MassTransit Bus Outbox bound to <c>AccountsDbContext</c>: the message is
/// written in the same transaction as the business change and delivered only after commit.
/// </summary>
internal sealed class OutboxMessagePublisher(IPublishEndpoint publishEndpoint) : IAccountsMessagePublisher
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class => publishEndpoint.Publish(message, cancellationToken);
}
