using System.Collections.Concurrent;
using MassTransit;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

/// <summary>Controllable clock: real time plus an offset that tests can advance.</summary>
public sealed class TestClock : TimeProvider
{
    private long offsetTicks;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow().AddTicks(Interlocked.Read(ref offsetTicks));

    public void Advance(TimeSpan by) => Interlocked.Add(ref offsetTicks, by.Ticks);
}

/// <summary>Replaces the Resend adapter: captures composed emails delivered through the Bus Outbox.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> messages = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        messages.Enqueue(message);
        return Task.CompletedTask;
    }

    public int Count(string to, string template) => Matching(to, template).Count;

    /// <summary>Waits until the <paramref name="index"/>-th (0-based) email for the recipient/template arrives.</summary>
    public async Task<EmailMessage> WaitForAsync(string to, string template, int index = 0)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var found = Matching(to, template);
            if (found.Count > index)
            {
                return found[index];
            }

            if (timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"No '{template}' email #{index + 1} arrived.");
            }

            await Task.Delay(50, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private List<EmailMessage> Matching(string to, string template) =>
        messages.Where(m => string.Equals(m.To, to, StringComparison.OrdinalIgnoreCase) && m.Template == template).ToList();
}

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
