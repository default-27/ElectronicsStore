using System.Collections.Concurrent;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.IntegrationTesting;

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
