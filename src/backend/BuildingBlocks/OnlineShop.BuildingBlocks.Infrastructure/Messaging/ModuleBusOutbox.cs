using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OnlineShop.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// The scoped MassTransit Bus Outbox bound to one module's DbContext. MassTransit 8 registers a single scoped
/// <see cref="IPublishEndpoint"/> per bus, so with several modules calling <c>UseBusOutbox()</c> the last one
/// would capture every module's messages into its own DbContext. Module publishers use this type instead:
/// messages are added to <typeparamref name="TDbContext"/> (the same scoped instance the module saves) and
/// delivered by that context's outbox delivery service after commit.
/// </summary>
public sealed class ModuleBusOutbox<TDbContext>(IServiceProvider provider) : IDisposable
    where TDbContext : DbContext
{
    private EntityFrameworkScopedBusContextProvider<IBus, TDbContext>? context;

    public IPublishEndpoint PublishEndpoint =>
        (context ??= ActivatorUtilities.CreateInstance<EntityFrameworkScopedBusContextProvider<IBus, TDbContext>>(provider))
            .Context.PublishEndpoint;

    public void Dispose() => context?.Dispose();
}
