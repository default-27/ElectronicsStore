using System.Collections.Concurrent;
using MassTransit;
using OnlineShop.Modules.Accounts.Application.Abstractions;

namespace OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

/// <summary>Records every message Accounts publishes (still published through the real Bus Outbox).</summary>
public sealed class PublishedMessages
{
    private readonly ConcurrentQueue<object> messages = new();

    public void Add(object message) => messages.Enqueue(message);

    public IReadOnlyList<T> OfType<T>() => messages.OfType<T>().ToList();
}

internal sealed class RecordingPublisher(IPublishEndpoint publishEndpoint, PublishedMessages log) : IAccountsMessagePublisher
{
    public async Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class
    {
        await publishEndpoint.Publish(message, cancellationToken).ConfigureAwait(false);
        log.Add(message);
    }
}
